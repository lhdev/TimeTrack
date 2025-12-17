using System;
using System.Windows.Forms;
using TimeTrack.Interfaces;
using TimeTrack.Services;
using System.Runtime.InteropServices;

namespace TimeTrack
{
    public partial class Form1 : Form
    {
        private DateTime _startTime;
        private DateTime _startTimeOriginal;
        private TimeSpan _tempoAcumulado = TimeSpan.Zero;
        private bool _estaPausado = false;
        private bool _estaRodando = false;
        private readonly IStorageService _storage;
        private readonly string _currentUser;

        //time bloqueio
        private const uint TEMPO_LIMITE_INATIVIDADE = 10000;
        private bool _bloqueadoPorInatividade = false;

        public Form1()
        {
            InitializeComponent();
            _storage = new NetworkStorageService();
            _currentUser = Environment.UserName;
            lblUsuario.Text = $"Usuário: {_currentUser}";
            btnEnd.Enabled = false;
            btnPause.Enabled = false;
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtProjeto.Text))
            {
                MessageBox.Show("Informe o projeto.");
                return;
            }
            _startTime = DateTime.Now;
            _startTimeOriginal = DateTime.Now;
            _tempoAcumulado = TimeSpan.Zero;
            _estaRodando = true;
            _estaPausado = false;
            _bloqueadoPorInatividade = false;

            tmrRelogio.Start();
            btnStart.Enabled = false;
            btnPause.Enabled = true;
            btnEnd.Enabled = true;
            txtProjeto.Enabled = false;
            btnPause.Text = "Pausar";
        }

        private void btnPause_Click(object sender, EventArgs e)
        {
            TogglePause();
        }

        private void TogglePause()
        {
            if (!_estaPausado)
            {
                _tempoAcumulado += DateTime.Now - _startTime;
                _estaPausado = true;
                btnPause.Text = "Retomar"; 
            }
            else
            {
                _startTime = DateTime.Now;
                _estaPausado = false;
                btnPause.Text = "Pausar";
            }
        }

        private void btnEnd_Click(object sender, EventArgs e)
        {
            tmrRelogio.Stop();

            TimeSpan duracaoFinal = _tempoAcumulado;
            if (!_estaPausado)
                duracaoFinal += DateTime.Now - _startTime;

            var novoRegistro = new TimeEntry
            {
                Usuario = _currentUser,
                Projeto = txtProjeto.Text,
                Inicio = _startTimeOriginal,
                Fim = DateTime.Now,
                Duracao = duracaoFinal
            };

            try
            {
                _storage.Salvar(novoRegistro);
                MessageBox.Show($"Registrado com sucesso!\nTrabalho real: {duracaoFinal:hh\\:mm\\:ss}");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }

            _estaRodando = false;
            LimparInterface();
        }

        private void tmrRelogio_Tick(object sender, EventArgs e)
        {
            uint milissegundosInativo = IdleTimeFinder.GetIdleTime();

            if (_estaRodando && !_estaPausado && milissegundosInativo > TEMPO_LIMITE_INATIVIDADE)
            {
                PausarPorInatividade();
            }
            else if (_bloqueadoPorInatividade && milissegundosInativo < 500)
            {
                VerificarRetorno();
            }

            TimeSpan tempoAtual = _tempoAcumulado;
            if (!_estaPausado)
                tempoAtual += (DateTime.Now - _startTime);

            lblCronometro.Text = tempoAtual.ToString(@"hh\:mm\:ss");
        }

        private void PausarPorInatividade()
        {
            _tempoAcumulado += (DateTime.Now - _startTime) - TimeSpan.FromMilliseconds(TEMPO_LIMITE_INATIVIDADE);
            _estaPausado = true;
            _bloqueadoPorInatividade = true;
            btnPause.Text = "Retomar";

            this.WindowState = FormWindowState.Minimized;
            notifyIcon1.ShowBalloonTip(3000, "TimeTrack", "Pausado por inatividade.", ToolTipIcon.Info);
        }

        private void VerificarRetorno()
        {
            _bloqueadoPorInatividade = false;

            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.TopMost = true;
            this.Activate();

            string msg = $"Detectamos atividade! Deseja retomar o projeto '{txtProjeto.Text}'?";
            DialogResult result = MessageBox.Show(msg, "TimeTrack - Retorno", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (result == DialogResult.Yes)
            {
                _startTime = DateTime.Now;
                _estaPausado = false;
                btnPause.Text = "Pausar";
            }
            else
            {
                btnEnd_Click(null, null);
            }

            this.TopMost = false;
        }

        private void LimparInterface()
        {
            btnStart.Enabled = true;
            btnPause.Enabled = false;
            btnEnd.Enabled = false;
            txtProjeto.Enabled = true;
            txtProjeto.Clear();
            lblCronometro.Text = "00:00:00";
            _tempoAcumulado = TimeSpan.Zero;
            btnPause.Text = "Pausar";
            _bloqueadoPorInatividade = false;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (this.WindowState == FormWindowState.Minimized) notifyIcon1.Visible = true;
        }

        // --- ESTE É O MÉTODO QUE ESTAVA FALTANDO OU FORA DA CLASSE ---
        private void notifyIcon1_MouseDoubleClick(object sender, MouseEventArgs e)
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_estaRodando && e.CloseReason == CloseReason.UserClosing)
            {
                MessageBox.Show("Finalize o projeto antes de fechar!", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                e.Cancel = true;
            }
            else
            {
                base.OnFormClosing(e);
            }
        }
    } // Fim da Classe Form1

    // CLASSES AUXILIARES (FORA DO FORM1, MAS DENTRO DO NAMESPACE)
    internal static class IdleTimeFinder
    {
        [DllImport("user32.dll")]
        static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        public static uint GetIdleTime()
        {
            LASTINPUTINFO lastInPut = new LASTINPUTINFO();
            lastInPut.cbSize = (uint)Marshal.SizeOf(lastInPut);
            if (!GetLastInputInfo(ref lastInPut)) return 0;

            return ((uint)Environment.TickCount - lastInPut.dwTime);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct LASTINPUTINFO
    {
        public uint cbSize;
        public uint dwTime;
    }
}