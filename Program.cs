using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TimeTrack
{
    internal static class Program
    {
        /// <summary>
        /// Ponto de entrada principal para o aplicativo.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // Composition root: create concrete services and inject into Form1
            var storage = new TimeTrack.Services.NetworkStorageService();
            var idleDetector = new TimeTrack.Services.IdleDetector();

            Application.Run(new Form1(storage, idleDetector));
        }
    }
}
