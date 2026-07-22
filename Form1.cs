using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TimeTrack.Interfaces;
using TimeTrack.Services;
using System.Drawing;

namespace TimeTrack
{
    public partial class Form1 : Form
    {
        private readonly IIdleDetector _idleDetector;
        private readonly SessionTimer _session = new SessionTimer();
        private readonly List<string> _recentProjects;
        private DateTime _popupShownTime = DateTime.MinValue;
        private bool _startupLockTriggered = false;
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
            _currentUser = Environment.UserName;
            _recentProjects = LoadRecentProjects().ToList();
            ConfigureProjectTextAutoComplete();

            lblUsuario.Text = $"Usuário: {_currentUser}";
            btnEnd.Enabled = false;
            btnPause.Enabled = false;
            lblCronometro.ForeColor = _corNormal;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            EnsurePopupShownTime();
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
        }

        private void btnPause_Click(object sender, EventArgs e)
        {
            if (_session.EstaPausado)
                Retomar();
            else
                PausarManual();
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

            if (_session.EstaRodando && !_session.EstaPausado && idleMs >= TEMPO_LIMITE_INATIVIDADE)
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
            var novoRegistro = _session.End(_currentUser, txtProjeto.Text);

            try
            {
                await _storage.SalvarAsync(novoRegistro);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Falha ao salvar registro: " + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            MessageBox.Show( "Registro salvo com sucesso!\n"
                //$"Tempo trabalhado: {novoRegistro.Duracao:hh\\:mm\\:ss}\n" +
               //$"Tempo parado: {tempoParado:hh\\:mm\\:ss}"
            );

            LimparInterface();
        }

        private void LimparInterface()
        {
            btnStart.Enabled = true;
            btnPause.Enabled = false;
            btnEnd.Enabled = false;
            txtProjeto.Enabled = true;
            txtProjeto.Clear();

            lblCronometro.Text = "00:00:00";
            lblCronometro.ForeColor = _corNormal;

            
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;
            notifyIcon1.Visible = false;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_session.EstaRodando && e.CloseReason == CloseReason.UserClosing)
            {
                MessageBox.Show("Finalize o projeto antes de fechar!", "Aviso",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
        }

        private void ConfigureProjectTextAutoComplete()
        {
            txtProjeto.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            txtProjeto.AutoCompleteSource = AutoCompleteSource.CustomSource;
            txtProjeto.AutoCompleteCustomSource.Clear();
            txtProjeto.AutoCompleteCustomSource.AddRange(_recentProjects.ToArray());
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
