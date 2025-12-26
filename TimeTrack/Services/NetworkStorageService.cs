using System;
using System.IO;
using TimeTrack.Interfaces;

namespace TimeTrack.Services
{
    public class NetworkStorageService : IStorageService
    {
        private readonly string _diretorioBase = @"\\192.168.1.2\Publico\Tempo";
        private readonly string _arquivoNome = "registro_tempos.csv";

        public void Salvar(TimeEntry entry)
        {
            try
            {
                // 1. Pasta por usuário
                string pastaUsuario = Path.Combine(_diretorioBase, entry.Usuario.ToLower().Trim());
                if (!Directory.Exists(pastaUsuario))
                    Directory.CreateDirectory(pastaUsuario);

                string caminhoCompleto = Path.Combine(pastaUsuario, _arquivoNome);

                // 2. Lógica de cálculo conforme seu exemplo
                // Tempo Total (Fim - Inicio) = 10 minutos
                TimeSpan tempoTotalGeral = entry.Fim - entry.Inicio;

                // Tempo Trabalho = O que o usuário viu na tela (ex: 2 minutos)
                TimeSpan tempoTrabalho = entry.Duracao;

                // Tempo Parado = Total - Trabalho (ex: 10 - 2 = 8 minutos)
                TimeSpan tempoParado = tempoTotalGeral - tempoTrabalho;

                // 3. Formatação das strings (Exatamente como solicitado)
                string strInicio = entry.Inicio.ToString("dd/MM/yyyy HH:mm");
                string strFim = entry.Fim.ToString("dd/MM/yyyy HH:mm");

                // Formato hh:mm:ss para o Excel não arredondar
                string strTrabalho = tempoTrabalho.ToString(@"hh\:mm\:ss");
                string strParado = tempoParado.ToString(@"hh\:mm\:ss");

                // 4. Cabeçalho na ordem solicitada
                if (!File.Exists(caminhoCompleto))
                {
                    string cabecalho = "Usuario;Inicio;Projeto;Fim;Tempo_Trabalho;Tempo_Parado" + Environment.NewLine;
                    File.WriteAllText(caminhoCompleto, cabecalho);
                }

                // 5. Montagem da linha na ordem exata
                // Ordem: Usuario | Inicio | Projeto | Fim | Trabalho | Parado
                string linhaCsv = string.Format("{0};{1};{2};{3};{4};{5}",
                    entry.Usuario,
                    strInicio,
                    entry.Projeto,
                    strFim,
                    strTrabalho,
                    strParado);

                File.AppendAllLines(caminhoCompleto, new[] { linhaCsv });
            }
            catch (Exception ex)
            {
                throw new Exception("Erro ao salvar: " + ex.Message);
            }
        }
    }
}