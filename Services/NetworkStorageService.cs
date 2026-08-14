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

                // 2. Lógica de cálculo correta
                TimeSpan tempoTrabalho = entry.Fim - entry.Inicio;
                TimeSpan tempoParado = tempoTrabalho - entry.Duracao;
                if (tempoParado < TimeSpan.Zero) tempoParado = TimeSpan.Zero;
                TimeSpan tempoRealTrabalho = tempoTrabalho - tempoParado;
                if (tempoRealTrabalho < TimeSpan.Zero) tempoRealTrabalho = TimeSpan.Zero;

                // Tempo total decorrido (relógio) e tempo de reunião separado
                TimeSpan tempoReuniao = entry.TempoReuniao;
                if (tempoReuniao < TimeSpan.Zero) tempoReuniao = TimeSpan.Zero;
                // tempoTrabalho = Fim - Inicio (relógio)
                // tempoParado já calculado acima
                // tempoRealTrabalho = tempoTrabalho - tempoParado

                // 3. Formatação das strings
                string strInicio = entry.Inicio.ToString("dd/MM/yyyy HH:mm:ss");
                string strFim = entry.Fim.ToString("dd/MM/yyyy HH:mm:ss");
                string strTrabalho = tempoTrabalho.ToString(@"hh\:mm\:ss");
                string strReuniao = tempoReuniao.ToString(@"hh\:mm\:ss");
                string strParado = tempoParado.ToString(@"hh\:mm\:ss");
                string strRealTrabalho = tempoRealTrabalho.ToString(@"hh\:mm\:ss");

                // 4. Cabeçalho na ordem solicitada
                if (!File.Exists(caminhoCompleto))
                {
                    string cabecalho = "Usuario;Inicio;Projeto;Fim;Tempo_Trabalho;Tempo_Reuniao;Tempo_Parado;Tempo_Real_Trabalho" + Environment.NewLine;
                    try
                    {
                        File.WriteAllText(caminhoCompleto, cabecalho);
                    }
                    catch (IOException ioEx)
                    {
                        throw new IOException("Arquivo de registro está aberto. Feche a planilha e tente novamente.", ioEx);
                    }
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
                try
                {
                    await Task.Run(() => File.AppendAllLines(caminhoCompleto, new[] { linhaCsv }));
                }
                catch (IOException ioEx)
                {
                    throw new IOException("Arquivo de registro está aberto. Feche a planilha e tente novamente.", ioEx);
                }
            }
            catch (Exception ex)
            {
                throw new Exception("Erro ao salvar: " + ex.Message, ex);
            }
        }
    }
}