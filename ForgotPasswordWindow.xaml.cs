using System;
using System.Windows;
using LuminaKids.Data;

namespace LuminaKids
{
    public partial class ForgotPasswordWindow : Window
    {
        public ForgotPasswordWindow() => InitializeComponent();

        private async void BtnSolicitar_Click(object sender, RoutedEventArgs e)
        {
            ErrorBorder1.Visibility = Visibility.Collapsed;
            string input = TxtCorreoUsuario.Text.Trim();
            if (string.IsNullOrEmpty(input))
            {
                TxtError1.Text = "⚠️ Ingresa tu correo electrónico o nombre de usuario.";
                ErrorBorder1.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                BtnSolicitar.IsEnabled = false;
                var (codigo, nombre) = await DatabaseHelper.SolicitarRecuperacionAsync(input);

                if (codigo == null)
                {
                    TxtError1.Text = "⚠️ No se encontró una cuenta con ese correo o usuario.";
                    ErrorBorder1.Visibility = Visibility.Visible;
                    return;
                }

                // Mostrar código en pantalla (sin SMTP por ahora)
                TxtCodigoInfo.Text = $"Se generó un código de recuperación para {nombre}.\n\n" +
                                     $"🔑 Tu código es: {codigo}\n\n" +
                                     "(En el futuro se enviará por correo electrónico)";

                PanelPaso1.Visibility = Visibility.Collapsed;
                PanelPaso2.Visibility = Visibility.Visible;
                TxtSubtitulo.Text = "Ingresa el código y tu nueva contraseña";
            }
            catch (Exception ex)
            {
                TxtError1.Text = $"⚠️ Error: {ex.Message}";
                ErrorBorder1.Visibility = Visibility.Visible;
            }
            finally
            {
                BtnSolicitar.IsEnabled = true;
            }
        }

        private async void BtnCambiar_Click(object sender, RoutedEventArgs e)
        {
            ErrorBorder2.Visibility = Visibility.Collapsed;
            string codigo = TxtCodigo.Text.Trim();
            string pass = TxtNuevaPass.Password;
            string pass2 = TxtConfirmarPass.Password;

            if (codigo.Length != 6)
            {
                TxtError2.Text = "⚠️ El código debe ser de 6 dígitos.";
                ErrorBorder2.Visibility = Visibility.Visible;
                return;
            }
            if (pass.Length < 4)
            {
                TxtError2.Text = "⚠️ La contraseña debe tener al menos 4 caracteres.";
                ErrorBorder2.Visibility = Visibility.Visible;
                return;
            }
            if (pass != pass2)
            {
                TxtError2.Text = "⚠️ Las contraseñas no coinciden.";
                ErrorBorder2.Visibility = Visibility.Visible;
                return;
            }

            try
            {
                bool ok = await DatabaseHelper.ValidarCodigoYCambiarContrasenaAsync(codigo, pass);
                if (!ok)
                {
                    TxtError2.Text = "⚠️ Código inválido o expirado. Solicita uno nuevo.";
                    ErrorBorder2.Visibility = Visibility.Visible;
                    return;
                }

                PanelPaso2.Visibility = Visibility.Collapsed;
                PanelExito.Visibility = Visibility.Visible;
                TxtSubtitulo.Text = "";
            }
            catch (Exception ex)
            {
                TxtError2.Text = $"⚠️ Error: {ex.Message}";
                ErrorBorder2.Visibility = Visibility.Visible;
            }
        }

        private void BtnVolver_Click(object sender, RoutedEventArgs e) => Close();
    }
}
