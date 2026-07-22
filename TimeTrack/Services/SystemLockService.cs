using System;
using System.Runtime.InteropServices;

namespace TimeTrack.Services
{
    internal static class SystemLockService
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool LockWorkStation();

        public static void TryLock()
        {
            try
            {
                LockWorkStation();
            }
            catch
            {
                // Ignore failures to lock workstation to avoid crashing the app.
            }
        }
    }
}
