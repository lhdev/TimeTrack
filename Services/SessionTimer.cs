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

        private DateTime? _inicioPausa = null;

        private bool _estaPausado = false;
        private bool _estaRodando = false;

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
            _startTime = _now();
            _startTimeOriginal = _now();
            _tempoAcumulado = TimeSpan.Zero;
            _tempoPausaAcumulado = TimeSpan.Zero;
            _inicioPausa = null;
            _estaRodando = true;
            _estaPausado = false;
        }

        public void PauseManual()
        {
            if (!_estaRodando) return;
            _tempoAcumulado += _now() - _startTime;
            _inicioPausa = _now();
            _estaPausado = true;
        }

        public void Resume()
        {
            if (!_estaRodando) return;
            if (_inicioPausa.HasValue)
            {
                _tempoPausaAcumulado += _now() - _inicioPausa.Value;
                _inicioPausa = null;
            }

            _startTime = _now();
            _estaPausado = false;
        }

        public void PauseByInactivity(DateTime inicioRealPausa)
        {
            if (!_estaRodando) return;
            _tempoAcumulado += inicioRealPausa - _startTime;
            _inicioPausa = inicioRealPausa;
            _estaPausado = true;
        }

        public TimeSpan GetElapsed()
        {
            TimeSpan tempoAtual = _tempoAcumulado;
            if (!_estaPausado && _estaRodando)
                tempoAtual += _now() - _startTime;
            return tempoAtual;
        }

        public TimeSpan GetPauseAccumulated()
        {
            TimeSpan pause = _tempoPausaAcumulado;
            if (_inicioPausa.HasValue)
                pause += _now() - _inicioPausa.Value;
            return pause;
        }

        public TimeEntry End(string usuario, string projeto, bool ehReuniao)
        {
            if (!_estaPausado)
                _tempoAcumulado += _now() - _startTime;
            else if (_inicioPausa.HasValue)
                _tempoPausaAcumulado += _now() - _inicioPausa.Value;

            var entry = new TimeEntry
            {
                Usuario = usuario,
                Projeto = projeto,
                Inicio = _startTimeOriginal,
                Fim = DateTime.Now,
                Duracao = _tempoAcumulado,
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
            _estaRodando = false;
            _estaPausado = false;
        }
    }
}
