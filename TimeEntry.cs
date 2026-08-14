using System;

namespace TimeTrack
{
    public class TimeEntry
    {
        public string Usuario { get; set; }
        public string Projeto { get; set; }
        public DateTime Inicio { get; set; }
        public DateTime Fim { get; set; }

        // TEMPO REAL DE TRABALHO (já descontando pausas)
        public TimeSpan Duracao { get; set; }
        // Tempo acumulado em reuniões dentro deste intervalo
        public TimeSpan TempoReuniao { get; set; }
        public bool EhReuniao { get; set; }

        public string FormatarParaArquivo()
        {
            // Tempo total decorrido (relógio)
            TimeSpan tempoTotal = Fim - Inicio;

            // Tempo parado = tudo que não foi trabalho
            TimeSpan tempoParado = tempoTotal - Duracao;

            if (tempoParado < TimeSpan.Zero)
                tempoParado = TimeSpan.Zero;

                 return $"{Usuario} inicio:{Inicio:HH:mm:ss dd/MM/yyyy} " +
                     $"termino:{Fim:HH:mm:ss dd/MM/yyyy} " +
                     $"projeto:{Projeto} " +
                     $"Tempo Trabalho:{Duracao:hh\\:mm\\:ss} " +
                     $"Tempo Reuniao:{TempoReuniao:hh\\:mm\\:ss} " +
                     $"Tempo Parado:{tempoParado:hh\\:mm\\:ss}";
        }
    }
}
