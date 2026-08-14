using System;

namespace TimeTrack.Services
{
    public class SessionTimer
    {
        private DateTime _startTime;
        private DateTime _startTimeOriginal;
        private readonly Func<DateTime> _now;

        private TimeSpan _tempoAcumulado = TimeSpan.Zero;
        private TimeSpan _tempoPausaAcumulado = TimeSpan.Zero;
        private TimeSpan _tempoReuniaoAcumulado = TimeSpan.Zero;

        private DateTime? _inicioPausa = null;
        private DateTime? _inicioReuniao = null;

        private bool _estaPausado = false;
        private bool _estaRodando = false;
        private bool _estaEmReuniao = false;

        public bool EstaRodando => _estaRodando;
        public bool EstaPausado => _estaPausado;
        public DateTime InicioOriginal => _startTimeOriginal;

        public SessionTimer()
            : this(() => DateTime.Now)
        {
        }

        // For testability, allow injecting a date/time provider
        public SessionTimer(Func<DateTime> nowProvider)
        {
            _now = nowProvider ?? throw new ArgumentNullException(nameof(nowProvider));
        }

        public void Start()
        {
            DateTime now = _now();
            _startTime = now;
            _startTimeOriginal = now;
            _tempoAcumulado = TimeSpan.Zero;
            _tempoPausaAcumulado = TimeSpan.Zero;
            _inicioPausa = null;
            _estaRodando = true;
            _estaPausado = false;
        }

        public void PauseManual()
        {
            if (!_estaRodando) return;
            DateTime now = _now();
            _tempoAcumulado += now - _startTime;
            _inicioPausa = now;
            // if a meeting was active, end it and store accumulated meeting time
            if (_estaEmReuniao)
            {
                if (_inicioReuniao.HasValue)
                {
                    _tempoReuniaoAcumulado += now - _inicioReuniao.Value;
                    _inicioReuniao = null;
                }
                _estaEmReuniao = false;
            }

            _estaPausado = true;
        }

        public void Resume()
        {
            if (!_estaRodando) return;
            DateTime now = _now();
            if (_inicioPausa.HasValue)
            {
                _tempoPausaAcumulado += now - _inicioPausa.Value;
                _inicioPausa = null;
            }

            _startTime = now;
            _estaPausado = false;
        }

        public void PauseByInactivity(DateTime inicioRealPausa)
        {
            if (!_estaRodando) return;
            _tempoAcumulado += inicioRealPausa - _startTime;
            _inicioPausa = inicioRealPausa;
            // end any active meeting when pausing by inactivity
            if (_estaEmReuniao)
            {
                if (_inicioReuniao.HasValue)
                {
                    _tempoReuniaoAcumulado += inicioRealPausa - _inicioReuniao.Value;
                    _inicioReuniao = null;
                }
                _estaEmReuniao = false;
            }

            _estaPausado = true;
        }

        public TimeSpan GetElapsed()
        {
            DateTime now = _now();
            TimeSpan tempoAtual = _tempoAcumulado;
            if (!_estaPausado && _estaRodando)
                tempoAtual += now - _startTime;
            return tempoAtual;
        }

        public TimeSpan GetPauseAccumulated()
        {
            DateTime now = _now();
            TimeSpan pause = _tempoPausaAcumulado;
            if (_inicioPausa.HasValue)
                pause += now - _inicioPausa.Value;
            return pause;
        }

        public TimeSpan GetMeetingAccumulated()
        {
            DateTime now = _now();
            TimeSpan reuniao = _tempoReuniaoAcumulado;
            if (_inicioReuniao.HasValue)
                reuniao += now - _inicioReuniao.Value;
            return reuniao;
        }

        public bool EstaEmReuniao => _estaEmReuniao;

        public void StartMeeting()
        {
            if (!_estaRodando || _estaEmReuniao) return;
            _inicioReuniao = _now();
            _estaEmReuniao = true;
        }

        public void EndMeeting()
        {
            if (!_estaEmReuniao) return;
            DateTime now = _now();
            if (_inicioReuniao.HasValue)
            {
                _tempoReuniaoAcumulado += now - _inicioReuniao.Value;
                _inicioReuniao = null;
            }
            _estaEmReuniao = false;
        }

        public TimeEntry End(string usuario, string projeto, bool ehReuniao)
        {
            DateTime now = _now();
            if (!_estaPausado)
                _tempoAcumulado += now - _startTime;
            else if (_inicioPausa.HasValue)
                _tempoPausaAcumulado += now - _inicioPausa.Value;

            // finalize any ongoing meeting interval
            if (_estaEmReuniao && _inicioReuniao.HasValue)
            {
                _tempoReuniaoAcumulado += now - _inicioReuniao.Value;
                _inicioReuniao = null;
                _estaEmReuniao = false;
            }

            var entry = new TimeEntry
            {
                Usuario = usuario,
                Projeto = projeto,
                Inicio = _startTimeOriginal,
                Fim = now,
                Duracao = _tempoAcumulado,
                TempoReuniao = _tempoReuniaoAcumulado,
                EhReuniao = ehReuniao
            };

            Reset();
            return entry;
        }

        private void Reset()
        {
            _tempoAcumulado = TimeSpan.Zero;
            _tempoPausaAcumulado = TimeSpan.Zero;
            _inicioPausa = null;
            _tempoReuniaoAcumulado = TimeSpan.Zero;
            _inicioReuniao = null;
            _estaEmReuniao = false;
            _estaRodando = false;
            _estaPausado = false;
        }
    }
}
