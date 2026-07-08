using System;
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

        private const uint TEMPO_LIMITE_INATIVIDADE = 600000; // 10 minutos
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

            lblUsuario.Text = $"Usuário: {_currentUser}";
            btnEnd.Enabled = false;
            btnPause.Enabled = false;
            lblCronometro.ForeColor = _corNormal;
        }

        private void notifyIcon1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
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

            AtualizarCorCronometro();
            tmrRelogio.Start();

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

            WindowState = FormWindowState.Minimized;
            notifyIcon1.ShowBalloonTip(
                3000,
                "TimeTrack",
                "Pausado por inatividade.",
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
            // ❗ Se for NÃO, permanece pausado e não pergunta novamente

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

            MessageBox.Show(
                $"Tempo trabalhado: {novoRegistro.Duracao:hh\\:mm\\:ss}\n" +
                $"Tempo parado: {tempoParado:hh\\:mm\\:ss}"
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

            // SessionTimer already reset on End(); ensure UI flags cleared
            _bloqueadoPorInatividade = false;
            _aguardandoConfirmacaoRetorno = false;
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
    }

}
