using System;

namespace TimeTrack
{
    public class TimeEntry
    {
        public string Usuario { get; set; }
        public string Projeto { get; set; }
        public DateTime Inicio { get; set; }
        public DateTime Fim { get; set; }
        public TimeSpan Duracao { get; set; }

        public string FormatarParaArquivo()
        {
            // Calcula o tempo parado para o log
            TimeSpan tempoTotalBruto = Fim - Inicio;
            TimeSpan tempoParado = tempoTotalBruto - Duracao;

            return $"{Usuario} inicio:{Inicio:HH:mm:ss dd/MM/yyyy} termino:{Fim:HH:mm:ss dd/MM/yyyy} " +
                   $"projeto: {Projeto} Tempo Projeto : {Duracao:hh\\:mm\\:ss} Tempo Parado : {tempoParado:hh\\:mm\\:ss}";
        }
    }
}