using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace LuminaKids
{
    public partial class App : Application
    {
        public App()
        {
            // ===== Manejadores globales de excepciones =====
            // En vez de que la app se cierre silenciosamente cuando algo falla
            // en un async void, un binding o el dispatcher, registramos a un
            // archivo crash.log y mostramos un MessageBox con el detalle.

            // 1) Excepciones en el thread UI (dispatcher)
            DispatcherUnhandledException += (s, e) =>
            {
                LogCrash("DispatcherUnhandledException", e.Exception);
                LuminaDialog.Error(
                    "Ocurrió un error en la interfaz:\n\n" + e.Exception.Message +
                    "\n\nSe guardó el detalle en 'crash.log' (al lado del ejecutable).");
                // Marcar como manejada para que la app NO se cierre.
                e.Handled = true;
            };

            // 2) Excepciones en cualquier otro thread (background)
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                    LogCrash("AppDomain.UnhandledException", ex);
            };

            // 3) Tareas async que se descartaron sin observar la excepción
            //    (la causa más común de cierres silenciosos en async void).
            TaskScheduler.UnobservedTaskException += (s, e) =>
            {
                LogCrash("UnobservedTaskException", e.Exception);
                e.SetObserved();
            };
        }

        private static void LogCrash(string tipo, Exception ex)
        {
            try
            {
                var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.log");
                var msg = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {tipo}\n" +
                          $"  Mensaje: {ex.Message}\n" +
                          $"  Tipo:    {ex.GetType().FullName}\n" +
                          $"  Stack:\n{ex.StackTrace}\n";
                if (ex.InnerException != null)
                    msg += $"  Inner:   {ex.InnerException.GetType().FullName}: {ex.InnerException.Message}\n" +
                           $"  Inner Stack:\n{ex.InnerException.StackTrace}\n";
                msg += new string('-', 70) + "\n";
                File.AppendAllText(path, msg);
            }
            catch
            {
                // Si ni siquiera podemos escribir el log, no hay nada más que hacer.
            }
        }
    }
}
