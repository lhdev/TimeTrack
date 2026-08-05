using System;
using System.IO;
using System.Threading.Tasks;
using TimeTrack.Interfaces;

namespace TimeTrack.Services
{
    public class NetworkStorageService : IStorageService
    {
        private readonly string _diretorioBase = @"\\192.168.1.2\Publico\Tempo";
        private readonly string _arquivoNome = "registro_tempos.csv";

        public async Task SalvarAsync(TimeEntry entry)
        {
            try
            {
                // 1. Pasta por usuário
                string pastaUsuario = Path.Combine(_diretorioBase, entry.Usuario.ToLower().Trim());
                if (!Directory.Exists(pastaUsuario))
                    Directory.CreateDirectory(pastaUsuario);

                string caminhoCompleto = Path.Combine(pastaUsuario, _arquivoNome);

                // 2. Lógica de cálculo conforme seu exemplo
                TimeSpan tempoTotalGeral = entry.Fim - entry.Inicio;
                TimeSpan tempoTrabalho = entry.Duracao;
                TimeSpan tempoParado = tempoTotalGeral - tempoTrabalho;
                if (tempoParado < TimeSpan.Zero) tempoParado = TimeSpan.Zero;
                TimeSpan tempoRealTrabalho = tempoTrabalho - tempoParado;
                if (tempoRealTrabalho < TimeSpan.Zero) tempoRealTrabalho = TimeSpan.Zero;

                TimeSpan tempoTrabalhoNormal = entry.EhReuniao ? TimeSpan.Zero : tempoTrabalho;
                TimeSpan tempoReuniao = entry.EhReuniao ? tempoTrabalho : TimeSpan.Zero;

                // 3. Formatação das strings
                string strInicio = entry.Inicio.ToString("dd/MM/yyyy HH:mm");
                string strFim = entry.Fim.ToString("dd/MM/yyyy HH:mm");
                string strTrabalho = tempoTrabalhoNormal.ToString(@"hh\:mm\:ss");
                string strReuniao = tempoReuniao.ToString(@"hh\:mm\:ss");
                string strParado = tempoParado.ToString(@"hh\:mm\:ss");
                string strRealTrabalho = tempoRealTrabalho.ToString(@"hh\:mm\:ss");

                // 4. Cabeçalho na ordem solicitada
                if (!File.Exists(caminhoCompleto))
                {
                    string cabecalho = "Usuario;Inicio;Projeto;Fim;Tempo_Trabalho;Tempo_Reuniao;Tempo_Parado;Tempo_Real_Trabalho" + Environment.NewLine;
                    File.WriteAllText(caminhoCompleto, cabecalho);
                }

                // 5. Montagem da linha
                string linhaCsv = string.Format("{0};{1};{2};{3};{4};{5};{6};{7}",
                    entry.Usuario,
                    strInicio,
                    entry.Projeto,
                    strFim,
                    strTrabalho,
                    strReuniao,
                    strParado,
                    strRealTrabalho);

                // Execute file append on a background thread to avoid blocking UI in .NET Framework
                await Task.Run(() => File.AppendAllLines(caminhoCompleto, new[] { linhaCsv }));
            }
            catch (Exception ex)
            {
                throw new Exception("Erro ao salvar: " + ex.Message, ex);
            }
        }
    }
}