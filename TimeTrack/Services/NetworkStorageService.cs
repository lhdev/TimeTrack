using System;
using System.IO;
using TimeTrack.Interfaces;

namespace TimeTrack.Services
{
    public class NetworkStorageService : IStorageService
    {
        private readonly string _diretorio = @"\\192.168.1.2\Publico\Tempo";
        private readonly string _arquivoNome = "registro_tempos.txt";

        public void Salvar(TimeEntry entry)
        {
            try
            {
                if (!Directory.Exists(_diretorio))
                    Directory.CreateDirectory(_diretorio);

                string caminhoCompleto = Path.Combine(_diretorio, _arquivoNome);

                // Grava a linha formatada
                File.AppendAllLines(caminhoCompleto, new[] { entry.FormatarParaArquivo() });
            }
            catch (Exception ex)
            {
                throw new Exception("Erro ao acessar a rede: " + ex.Message);
            }
        }
    }
}