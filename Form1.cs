using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using TimeTrack.Interfaces;
using TimeTrack.Services;
using System.Drawing;
using DocumentFormat.OpenXml.Packaging;
using Spreadsheet = DocumentFormat.OpenXml.Spreadsheet;

namespace TimeTrack
{
    public partial class Form1 : Form
    {
        private readonly IIdleDetector _idleDetector;
        private readonly SessionTimer _session = new SessionTimer();
        private readonly List<string> _recentProjects;
        private readonly List<string> _costCenterHistory;
        private DateTime _lastCostCenterHistoryLoadDate = DateTime.MinValue;
        private bool _costCenterHistoryLoadStarted;
        private DateTime _popupShownTime = DateTime.MinValue;
        private bool _startupLockTriggered = false;
        private readonly string[] COST_CENTER_WORKBOOK_PATHS = new[]
        {
            @"\\192.168.1.2\Contratos\Centro de custo.xlsx",
            @"P:\\Contratos\\Centro de custo.xlsx"
        };
        private bool _costCenterHistoryWarningShown = false;
        private bool _bloqueadoPorStartup = false;
        private TimeSpan _startupLockInterval = TEMPO_SEM_TEXTO;

        private const uint TEMPO_LIMITE_INATIVIDADE = 600000; // 10 minutos em milissegundos
        private static readonly TimeSpan TEMPO_SEM_TEXTO = TimeSpan.FromMinutes(10); // 10 minutos
        private const int MAX_RECENT_PROJECTS = 3;
        private const string RECENT_PROJECTS_FILE = "recent_projects.txt";
        // Referência:
        // 3 minutos  = 180000 ms
        // 5 minutos  = 300000 ms
        // 10 minutos = 600000 ms
        // 15 minutos = 900000 ms

        private bool _bloqueadoPorInatividade = false;
        private bool _isMeetingSession = false;

        //  CONTROLE DE NOTIFICAÇÃO
        private bool _aguardandoConfirmacaoRetorno = false;

        private readonly IStorageService _storage;
        private readonly string _currentUser;

        private readonly Color _corPausado = Color.DarkRed;
        private readonly Color _corNormal = SystemColors.ControlText;

        public Form1()
            : this(new NetworkStorageService(), new TimeTrack.Services.IdleDetector())
        {
        }

        public Form1(IStorageService storage, IIdleDetector idleDetector)
        {
            InitializeComponent();
            _storage = storage ?? throw new ArgumentNullException(nameof(storage));
            _idleDetector = idleDetector ?? throw new ArgumentNullException(nameof(idleDetector));
            DisableCloseButton();
            _currentUser = Environment.UserName;
            _costCenterHistory = new List<string>();
            _recentProjects = LoadRecentProjects().ToList();
            ConfigureProjectTextAutoComplete();
            BeginCostCenterHistoryLoad();
            SystemEvents.SessionEnding += SystemEvents_SessionEnding;

            lblUsuario.Text = $"Usuário: {_currentUser}";
            btnEnd.Enabled = false;
            btnPause.Enabled = false;
            btnMeeting.Enabled = false;
            lblCronometro.ForeColor = _corNormal;
            UpdateMeetingButtonState();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnsurePopupShownTime();
            RefreshCostCenterHistoryIfNeeded();
        }
        
        private void EnsurePopupShownTime()
        {
            if (_popupShownTime == DateTime.MinValue)
            {
                _popupShownTime = DateTime.Now;
            }
            
            if (tmrRelogio != null && !tmrRelogio.Enabled)
            {
                tmrRelogio.Start();
            }
        }

        private void notifyIcon1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            EnsurePopupShownTime();
        }

        private void AtualizarCorCronometro()
        {
            lblCronometro.ForeColor = _session.EstaPausado ? _corPausado : _corNormal;
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtProjeto.Text))
            {
                MessageBox.Show("Informe o projeto.");
                return;
            }

            _session.Start();
            _isMeetingSession = false;
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;

            AddProjectToHistory(txtProjeto.Text.Trim());
            AtualizarCorCronometro();
            tmrRelogio.Start();
            MinimizeOnStart();

            btnStart.Enabled = false;
            btnPause.Enabled = true;
            btnEnd.Enabled = true;
            txtProjeto.Enabled = false;
            btnPause.Text = "Pausar";
            btnMeeting.Text = "Reunião";
            UpdateMeetingButtonState();
        }

        private void btnMeeting_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtProjeto.Text))
            {
                MessageBox.Show("Informe o projeto.");
                return;
            }

            if (_session.EstaRodando)
            {
                if (_isMeetingSession)
                    return;

                _isMeetingSession = true;
                _session.StartMeeting();
                btnMeeting.Enabled = false;
                btnMeeting.Text = "Reunião ativa";
                // while in meeting, use the pause button as 'Retomar' to leave the meeting
                btnPause.Text = "Retomar";
                return;
            }

            _session.Start();
            _isMeetingSession = true;
            _session.StartMeeting();
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;

            AddProjectToHistory(txtProjeto.Text.Trim());
            AtualizarCorCronometro();
            tmrRelogio.Start();
            MinimizeOnStart();

            btnStart.Enabled = false;
            btnMeeting.Enabled = false;
            btnPause.Enabled = true;
            btnEnd.Enabled = true;
            txtProjeto.Enabled = false;
            // during a meeting, the pause button acts as 'Retomar' to finish the meeting
            btnPause.Text = "Retomar";
            btnMeeting.Text = "Reunião ativa";
            UpdateMeetingButtonState();
        }

        private void txtProjeto_TextChanged(object sender, EventArgs e)
        {
            UpdateMeetingButtonState();
        }

        private void UpdateMeetingButtonState()
        {
            bool podeAtivarReuniao = !string.IsNullOrWhiteSpace(txtProjeto.Text) && (!_session.EstaRodando || !_isMeetingSession);
            btnMeeting.Enabled = podeAtivarReuniao;
            if (!_session.EstaRodando)
                btnMeeting.Text = "Reunião";
            else if (_isMeetingSession)
                btnMeeting.Text = "Reunião ativa";
            else
                btnMeeting.Text = "Reunião";
        }

        private void btnPause_Click(object sender, EventArgs e)
        {
            if (_isMeetingSession)
            {
                // when in meeting, pause button functions as 'Retomar' (end meeting)
                EndMeetingUI();
                return;
            }

            if (_session.EstaPausado)
                Retomar();
            else
                PausarManual();
        }

        private void EndMeetingUI()
        {
            _session.EndMeeting();
            _isMeetingSession = false;
            // restore normal pause label
            btnPause.Text = "Pausar";
            btnMeeting.Text = "Reunião";
            AtualizarCorCronometro();
            UpdateMeetingButtonState();
        }

        private void PausarManual()
        {
            _session.PauseManual();
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;

            btnPause.Text = "Retomar";
            AtualizarCorCronometro();
        }

        private void Retomar()
        {
            _session.Resume();
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;

            btnPause.Text = "Pausar";
            AtualizarCorCronometro();
        }

        private void tmrRelogio_Tick(object sender, EventArgs e)
        {
            RefreshCostCenterHistoryIfNeeded();
            uint idleMs = _idleDetector.GetIdleTime();

            if (!_startupLockTriggered && string.IsNullOrWhiteSpace(txtProjeto.Text) && _popupShownTime != DateTime.MinValue && DateTime.Now - _popupShownTime >= _startupLockInterval)
            {
                _startupLockTriggered = true;
                _bloqueadoPorStartup = true;
                MinimizeOnStart();
                TryLockWorkstation();
                notifyIcon1.ShowBalloonTip(
                    3000,
                    "TimeTrack",
                    $"Nenhum projeto inserido em {(int)_startupLockInterval.TotalMinutes} minutos. Notebook bloqueado.",
                    ToolTipIcon.Info
                );
            }

            if (_bloqueadoPorStartup && !_aguardandoConfirmacaoRetorno && idleMs < 500)
            {
                HandleStartupUnlock();
            }

            if (_session.EstaRodando && !_session.EstaPausado && !_isMeetingSession && idleMs >= TEMPO_LIMITE_INATIVIDADE)
            {
                PausarPorInatividade(idleMs);
            }
            else if (_bloqueadoPorInatividade && !_aguardandoConfirmacaoRetorno && idleMs < 500)
            {
                VerificarRetorno();
            }

            TimeSpan tempoAtual = _session.GetElapsed();
            lblCronometro.Text = tempoAtual.ToString(@"hh\:mm\:ss");
        }

        private void PausarPorInatividade(uint idleMs)
        {
            DateTime agora = DateTime.Now;
            DateTime inicioRealPausa = agora.AddMilliseconds(-idleMs);

            _session.PauseByInactivity(inicioRealPausa);

            _bloqueadoPorInatividade = true;
            _aguardandoConfirmacaoRetorno = false;

            btnPause.Text = "Retomar";
            AtualizarCorCronometro();

            MinimizeOnStart();
            TryLockWorkstation();

            notifyIcon1.ShowBalloonTip(
                3000,
                "TimeTrack",
                "Pausado por inatividade e bloqueado.",
                ToolTipIcon.Info
            );
        }

        private void VerificarRetorno()
        {
            _aguardandoConfirmacaoRetorno = true;

            Show();
            WindowState = FormWindowState.Normal;
            TopMost = true;
            Activate();
            EnsurePopupShownTime();

            var result = MessageBox.Show(
                $"Detectamos atividade! Deseja retomar o projeto '{txtProjeto.Text}'?",
                "TimeTrack - Retorno",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
            {
                Retomar();
            }
            else
            {
                btnEnd_Click(null, EventArgs.Empty);
            }

            TopMost = false;
        }

        private void HandleStartupUnlock()
        {
            // Clear waiting state and prompt the user to start a project
            _aguardandoConfirmacaoRetorno = true;

            Show();
            WindowState = FormWindowState.Normal;
            TopMost = true;
            Activate();
            EnsurePopupShownTime();

            MessageBox.Show(
                "Notebook desbloqueado! Inicie um projeto no TimeTrack. Se não inserir nos próximos 5 minutos, o notebook será bloqueado novamente.",
                "TimeTrack - Iniciar Projeto",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );

            // Give focus to the project textbox so the user can type
            txtProjeto.Enabled = true;
            txtProjeto.Focus();

            _bloqueadoPorStartup = false;
            _aguardandoConfirmacaoRetorno = false;
            _startupLockTriggered = false;
            _startupLockInterval = TimeSpan.FromMinutes(5); // Reset to 5 minutes for next time
            _popupShownTime = DateTime.Now;

            TopMost = false;
        }

        private async void btnEnd_Click(object sender, EventArgs e)
        {
            tmrRelogio.Stop();

            var tempoParado = _session.GetPauseAccumulated();
            var novoRegistro = _session.End(_currentUser, txtProjeto.Text, _isMeetingSession);

            bool saved = false;
            while (!saved)
            {
                try
                {
                    await _storage.SalvarAsync(novoRegistro);
                    saved = true;
                }
                catch (IOException ioEx)
                {
                    var result = MessageBox.Show(
                        "Não foi possível salvar porque o arquivo de registro está aberto. Feche a planilha e clique em 'Tentar Novamente'.",
                        "Erro ao salvar",
                        MessageBoxButtons.RetryCancel,
                        MessageBoxIcon.Warning);

                    if (result == DialogResult.Cancel)
                    {
                        // allow user to decide later; keep UI state as-is
                        tmrRelogio.Start();
                        return;
                    }
                    // else loop and retry
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Falha ao salvar registro: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    break;
                }
            }

            if (saved)
            {
                MessageBox.Show("Registro salvo com sucesso!");
                LimparInterface();
            }
        }

        private void LimparInterface()
        {
            btnStart.Enabled = true;
            btnPause.Enabled = false;
            btnEnd.Enabled = false;
            txtProjeto.Enabled = true;
            txtProjeto.Clear();
            btnMeeting.Text = "Reunião";

            lblCronometro.Text = "00:00:00";
            lblCronometro.ForeColor = _corNormal;

            _bloqueadoPorInatividade = false;
            _isMeetingSession = false;
            _aguardandoConfirmacaoRetorno = false;
            notifyIcon1.Visible = false;
            UpdateMeetingButtonState();
        }

        private void SystemEvents_SessionEnding(object sender, SessionEndingEventArgs e)
        {
            if (!_session.EstaRodando)
                return;

            try
            {
                tmrRelogio?.Stop();
                var novoRegistro = _session.End(_currentUser, txtProjeto.Text, _isMeetingSession);
                _storage.SalvarAsync(novoRegistro).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Erro ao salvar apontamento durante desligamento: {ex.Message}");
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                WindowState = FormWindowState.Minimized;
                notifyIcon1.Visible = true;
            }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SystemEvents.SessionEnding -= SystemEvents_SessionEnding;
            base.OnFormClosed(e);
        }

        private void ConfigureProjectTextAutoComplete()
        {
            txtProjeto.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            txtProjeto.AutoCompleteSource = AutoCompleteSource.CustomSource;
            txtProjeto.AutoCompleteCustomSource.Clear();
            var historyItems = _recentProjects
                .Concat(_costCenterHistory)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            txtProjeto.AutoCompleteCustomSource.AddRange(historyItems);
        }

        private async void BeginCostCenterHistoryLoad()
        {
            if (_costCenterHistoryLoadStarted || IsDisposed)
                return;

            _costCenterHistoryLoadStarted = true;

            try
            {
                var history = await Task.Run(() => LoadCostCenterHistoryFromExcel().ToList());
                if (IsDisposed)
                    return;

                if (InvokeRequired)
                {
                    BeginInvoke(new Action(() => ApplyCostCenterHistory(history)));
                }
                else
                {
                    ApplyCostCenterHistory(history);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Falha ao carregar o histórico do centro de custo em background: {ex}");
            }
        }

        private void ApplyCostCenterHistory(IEnumerable<string> history)
        {
            _costCenterHistory.Clear();
            _costCenterHistory.AddRange(history ?? Enumerable.Empty<string>());
            _lastCostCenterHistoryLoadDate = DateTime.Today;
            ConfigureProjectTextAutoComplete();
        }

        private void RefreshCostCenterHistoryIfNeeded()
        {
            if (_lastCostCenterHistoryLoadDate.Date == DateTime.Today || _costCenterHistoryLoadStarted)
                return;

            BeginCostCenterHistoryLoad();
        }

        private IEnumerable<string> LoadCostCenterHistoryFromExcel()
        {
            string workbookPath = GetExistingCostCenterWorkbookPath();
            if (string.IsNullOrWhiteSpace(workbookPath))
            {
                ShowCostCenterHistoryWarning($"Arquivo do Centro de custo não encontrado em nenhum caminho configurado.");
                return Enumerable.Empty<string>();
            }

            try
            {
                using (var spreadsheet = SpreadsheetDocument.Open(workbookPath, false))
                {
                    WorkbookPart workbookPart = spreadsheet.WorkbookPart;
                    if (workbookPart == null)
                        return Enumerable.Empty<string>();

                    Spreadsheet.Sheet sheet = workbookPart.Workbook.Sheets.OfType<Spreadsheet.Sheet>().FirstOrDefault();
                    if (sheet == null)
                        return Enumerable.Empty<string>();

                    WorksheetPart worksheetPart = workbookPart.GetPartById(sheet.Id) as WorksheetPart;
                    if (worksheetPart == null)
                        return Enumerable.Empty<string>();

                    Spreadsheet.SharedStringTable sharedStringTable = workbookPart.SharedStringTablePart?.SharedStringTable;
                    var values = new List<string>();

                    foreach (Spreadsheet.Row row in worksheetPart.Worksheet.Descendants<Spreadsheet.Row>().Where(r => r.RowIndex.Value >= 7))
                    {
                        Spreadsheet.Cell cell = row.Elements<Spreadsheet.Cell>().FirstOrDefault(c => GetColumnName(c.CellReference) == "N");
                        if (cell == null)
                            continue;

                        string value = GetCellText(cell, sharedStringTable);
                        if (string.IsNullOrWhiteSpace(value))
                            continue;

                        values.Add(value.Trim());
                    }

                    return values
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Falha ao carregar histórico do Centro de custo: {ex}");
                ShowCostCenterHistoryWarning($"Erro ao ler o arquivo Centro de custo: {ex.Message}");
                return Enumerable.Empty<string>();
            }
        }

        private void ShowCostCenterHistoryWarning(string message)
        {
            if (_costCenterHistoryWarningShown)
                return;

            _costCenterHistoryWarningShown = true;
            Debug.WriteLine(message);
        }

        private string GetExistingCostCenterWorkbookPath()
        {
            foreach (var path in COST_CENTER_WORKBOOK_PATHS)
            {
                if (File.Exists(path))
                    return path;
            }
            return null;
        }

        private static string GetCellText(Spreadsheet.Cell cell, Spreadsheet.SharedStringTable sharedStringTable)
        {
            if (cell == null)
                return string.Empty;

            if (cell.DataType != null)
            {
                if (cell.DataType.Value == Spreadsheet.CellValues.SharedString)
                {
                    if (sharedStringTable != null && int.TryParse(cell.CellValue?.Text, out int index))
                    {
                        return sharedStringTable.ElementAt(index).InnerText;
                    }
                    return cell.CellValue?.Text ?? string.Empty;
                }

                if (cell.DataType.Value == Spreadsheet.CellValues.InlineString)
                {
                    return cell.InlineString?.Text?.Text ?? string.Empty;
                }
            }

            return cell.CellValue?.Text ?? string.Empty;
        }

        private static string GetColumnName(string cellReference)
        {
            if (string.IsNullOrWhiteSpace(cellReference))
                return string.Empty;

            string columnName = string.Empty;
            foreach (char ch in cellReference)
            {
                if (char.IsLetter(ch))
                    columnName += ch;
                else
                    break;
            }

            return columnName;
        }

        private void AddProjectToHistory(string projeto)
        {
            if (string.IsNullOrWhiteSpace(projeto))
                return;

            projeto = projeto.Trim();
            _recentProjects.RemoveAll(item => string.Equals(item, projeto, StringComparison.OrdinalIgnoreCase));
            _recentProjects.Insert(0, projeto);

            if (_recentProjects.Count > MAX_RECENT_PROJECTS)
                _recentProjects.RemoveRange(MAX_RECENT_PROJECTS, _recentProjects.Count - MAX_RECENT_PROJECTS);

            SaveRecentProjects(_recentProjects);
            ConfigureProjectTextAutoComplete();
        }

        private IEnumerable<string> LoadRecentProjects()
        {
            string path = GetRecentProjectsPath();
            if (!File.Exists(path))
                return Enumerable.Empty<string>();

            return File.ReadAllLines(path)
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MAX_RECENT_PROJECTS);
        }

        private void SaveRecentProjects(IEnumerable<string> projects)
        {
            string path = GetRecentProjectsPath();
            string directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory))
                Directory.CreateDirectory(directory);

            File.WriteAllLines(path, projects.Take(MAX_RECENT_PROJECTS));
        }

        private string GetRecentProjectsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appFolder = Path.Combine(appData, "TimeTrack");
            return Path.Combine(appFolder, RECENT_PROJECTS_FILE);
        }

        private void MinimizeOnStart()
        {
            WindowState = FormWindowState.Minimized;
            notifyIcon1.Visible = true;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr GetSystemMenu(IntPtr hWnd, bool bRevert);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DeleteMenu(IntPtr hMenu, uint uPosition, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DrawMenuBar(IntPtr hWnd);

        private const uint SC_CLOSE = 0xF060;
        private const uint MF_BYCOMMAND = 0x00000000;
        private const uint MF_REMOVE = 0x00001000;

        private void DisableCloseButton()
        {
            IntPtr hMenu = GetSystemMenu(this.Handle, false);
            if (hMenu != IntPtr.Zero)
            {
                DeleteMenu(hMenu, SC_CLOSE, MF_BYCOMMAND | MF_REMOVE);
                DrawMenuBar(this.Handle);
            }
        }

        private void TryLockWorkstation()
        {
            try
            {
                LockWorkStation();
            }
            catch
            {
                // não atrapalhar o app caso o bloqueio falhe
            }
        }
    }

}
