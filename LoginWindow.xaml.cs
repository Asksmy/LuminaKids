using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class LoginWindow : Window
    {
        private List<AreaAprendizaje> _areas = new();
        private List<CheckBox> _materiasCheckboxes = new();
        private bool _isSyncingPassword = false;

        // Ruta del archivo de credenciales guardadas
        private static readonly string _credFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "LuminaKids", "remember.dat");

        public LoginWindow()
        {
            InitializeComponent();
            CargarMateriasAsync();
            CargarCredencialesGuardadas();
        }

        // ===== RECORDARME =====
        private void CargarCredencialesGuardadas()
        {
            try
            {
                if (!File.Exists(_credFile)) return;
                string json = Encoding.UTF8.GetString(Convert.FromBase64String(File.ReadAllText(_credFile)));
                var creds = JsonSerializer.Deserialize<SavedCredentials>(json);
                if (creds == null) return;

                TxtLoginUser.Text   = creds.Usuario;
                TxtLoginPass.Password = creds.Password;
                if (TxtLoginPassVisible != null) TxtLoginPassVisible.Text = creds.Password;
                ChkRecordar.IsChecked = true;

                // Restaurar rol
                if (creds.EsAdmin)
                {
                    RolAdmin.IsChecked = true;
                    Rol_Checked(RolAdmin, null!);
                }
            }
            catch { /* Si el archivo está corrupto lo ignoramos */ }
        }

        private void GuardarCredenciales(string usuario, string password, bool esAdmin)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_credFile)!);
                var creds = new SavedCredentials { Usuario = usuario, Password = password, EsAdmin = esAdmin };
                string json  = JsonSerializer.Serialize(creds);
                string b64   = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
                File.WriteAllText(_credFile, b64);
            }
            catch { }
        }

        private static void BorrarCredenciales()
        {
            try { if (File.Exists(_credFile)) File.Delete(_credFile); } catch { }
        }

        private sealed class SavedCredentials
        {
            public string Usuario  { get; set; } = "";
            public string Password { get; set; } = "";
            public bool   EsAdmin  { get; set; }
        }

        private async void CargarMateriasAsync()
        {
            try
            {
                _areas = await DatabaseHelper.GetAreasAprendizajeAsync();
                PanelMaterias.Children.Clear();
                _materiasCheckboxes.Clear();
                foreach (var area in _areas)
                {
                    var cb = new CheckBox
                    {
                        Content = $"{LuminaKids.Helpers.IconHelper.GetAreaIcon(area.Nombre)} {area.Nombre}",
                        Tag = area.Id,
                        FontSize = 13,
                        Margin = new Thickness(0, 4, 18, 4),
                        Foreground = new System.Windows.Media.SolidColorBrush(
                            (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#333")),
                        Cursor = Cursors.Hand
                    };
                    _materiasCheckboxes.Add(cb);
                    PanelMaterias.Children.Add(cb);
                }
            }
            catch { /* Areas will load when DB is available */ }
        }

        private void TabLogin_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelLogin is null) return;
            AnimarPanel(PanelRegister, PanelLogin, false);
            AnimarIndicador(0);
        }

        private void TabRegister_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelRegister is null) return;
            AnimarPanel(PanelLogin, PanelRegister, true);
            AnimarIndicador(275);
        }

        private void AnimarIndicador(double targetX)
        {
            if (TabIndicatorTransform is null) return;
            var anim = new System.Windows.Media.Animation.DoubleAnimation(targetX, TimeSpan.FromMilliseconds(250))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
            };
            TabIndicatorTransform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
        }

        private void AnimarPanel(StackPanel ocultar, StackPanel mostrar, bool haciaIzquierda)
        {
            var transform = new System.Windows.Media.TranslateTransform(haciaIzquierda ? 400 : -400, 0);
            mostrar.RenderTransform = transform;
            mostrar.Visibility = Visibility.Visible;
            ocultar.Visibility = Visibility.Collapsed;

            var anim = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(300))
            {
                EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }
            };
            transform.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, anim);
        }

        private void Rol_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelBranding is null) return;
            bool esEstudiante = RolEstudiante.IsChecked == true;

            // Animate branding panel color
            var grad = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };

            if (esEstudiante)
            {
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#85C1E9"), 0));
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#5DADE2"), 0.4));
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#3498DB"), 1));
            }
            else
            {
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F4D03F"), 0));
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F8B739"), 0.4));
                grad.GradientStops.Add(new System.Windows.Media.GradientStop(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FF9F7A"), 1));
            }
            PanelBranding.Background = grad;

            // Tab indicator color
            if (TabIndicator != null)
                TabIndicator.Background = new System.Windows.Media.SolidColorBrush(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(esEstudiante ? "#3498DB" : "#F8B739"));

            if (BorderRolEstudiante != null && BorderRolAdmin != null)
            {
                if (esEstudiante)
                {
                    BorderRolEstudiante.Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#EBF5FB"));
                    BorderRolEstudiante.BorderBrush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#3498DB"));
                    
                    BorderRolAdmin.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White);
                    BorderRolAdmin.BorderBrush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#E8E8E8"));
                }
                else
                {
                    BorderRolAdmin.Background = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FFF9EC"));
                    BorderRolAdmin.BorderBrush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F8B739"));
                    
                    BorderRolEstudiante.Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Colors.White);
                    BorderRolEstudiante.BorderBrush = new System.Windows.Media.SolidColorBrush((System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#E8E8E8"));
                }
            }
        }

        private async void BtnLogin_Click(object sender, RoutedEventArgs e)
        {
            HideLoginMessages();
            string usuario = TxtLoginUser.Text.Trim();
            string password = ChkMostrarContra.IsChecked == true ? TxtLoginPassVisible.Text : TxtLoginPass.Password;
            bool esAdmin = RolAdmin.IsChecked == true;

            if (string.IsNullOrEmpty(usuario) || string.IsNullOrEmpty(password))
            {
                ShowLoginError("⚠️ Completa todos los campos.");
                return;
            }

            SetLoginBusy(true);
            try
            {
                string rol = esAdmin ? "admin" : "estudiante";
                var usuarioLogueado = await DatabaseHelper.ValidarLoginAsync(usuario, password, rol);

                if (usuarioLogueado == null)
                {
                    ShowLoginError("⚠️ Usuario o contraseña incorrectos.");
                    return;
                }

                // Guardar o borrar credenciales según el checkbox
                if (ChkRecordar.IsChecked == true)
                    GuardarCredenciales(usuario, password, esAdmin);
                else
                    BorrarCredenciales();

                LoginSuccessBorder.Visibility = Visibility.Visible;
                await Task.Delay(500);
                LoginSuccessBorder.Visibility = Visibility.Collapsed;
                _ = Task.Run(() => DatabaseHelper.LimpiarPreguntasViejasAsync());
                AbrirVentanaPrincipal(usuarioLogueado);
            }
            catch (Exception ex)
            {
                ShowLoginError($"⚠️ Error de conexión: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");
            }
            finally
            {
                SetLoginBusy(false);
            }
        }

        private void AbrirVentanaPrincipal(Usuario usuario)
        {
            if (usuario.Rol == "admin")
            {
                var w = new MainAdminWindow(usuario);
                w.Show();
            }
            else
            {
                var w = new MainStudentWindow(usuario);
                w.Show();
            }
            Close();
        }

        private async void BtnRegister_Click(object sender, RoutedEventArgs e)
        {
            HideRegisterMessages();
            string nombre = TxtNombre.Text.Trim();
            string apellido = TxtApellido.Text.Trim();
            string usuario = TxtRegUser.Text.Trim();
            string correo = TxtCorreo.Text.Trim();
            string pass = TxtRegPass.Password;
            string pass2 = TxtRegPass2.Password;
            string condicion = (CmbCondicion.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Sin especificar";
            string plan = (CmbPlan.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Plan Basico (Gratis)";

            // Materias seleccionadas
            var materiasSeleccionadas = _materiasCheckboxes
                .Where(cb => cb.IsChecked == true)
                .Select(cb => (int)cb.Tag)
                .ToList();

            if (string.IsNullOrEmpty(nombre) || string.IsNullOrEmpty(apellido) ||
                string.IsNullOrEmpty(usuario) || string.IsNullOrEmpty(pass))
            {
                ShowRegisterError("⚠️ Completa todos los campos obligatorios (*).");
                return;
            }
            if (pass.Length < 6)
            {
                ShowRegisterError("⚠️ La contraseña debe tener al menos 6 caracteres.");
                return;
            }
            if (!pass.Any(char.IsDigit))
            {
                ShowRegisterError("⚠️ La contraseña debe incluir al menos un número.");
                return;
            }
            if (pass != pass2)
            {
                ShowRegisterError("⚠️ Las contraseñas no coinciden.");
                return;
            }
            if (materiasSeleccionadas.Count == 0)
            {
                ShowRegisterError("⚠️ Selecciona al menos una materia a reforzar.");
                return;
            }

            SetRegisterBusy(true);
            try
            {
                int idNuevo = await DatabaseHelper.RegistrarEstudianteAsync(nombre, apellido, usuario, correo, pass, condicion, plan);

                // Guardar materias seleccionadas
                await DatabaseHelper.GuardarMateriasEstudianteAsync(idNuevo, materiasSeleccionadas);

                RegSuccessMsg.Text = $"✅ Estudiante \"{nombre} {apellido}\" registrado correctamente.";
                RegSuccessBorder.Visibility = Visibility.Visible;
                LimpiarFormulario();

                LuminaDialog.Success(
                    $"¡Registro exitoso!\n\nEstudiante: {nombre} {apellido}\nUsuario: {usuario}\nID: #{idNuevo}\nMaterias: {materiasSeleccionadas.Count}",
                    "Lumina Kids – Registro completado");
            }
            catch (Exception ex)
            {
                ShowRegisterError($"⚠️ Error al registrar: {ex.Message}");
            }
            finally
            {
                SetRegisterBusy(false);
            }
        }

        private void TxtOlvide_Click(object sender, MouseButtonEventArgs e)
        {
            var w = new ForgotPasswordWindow();
            w.Owner = this;
            w.ShowDialog();
        }

        private void SetLoginBusy(bool busy)
        {
            BtnLogin.IsEnabled = !busy;
            TxtLoginUser.IsEnabled = !busy;
            TxtLoginPass.IsEnabled = !busy;
            if (TxtLoginPassVisible != null) TxtLoginPassVisible.IsEnabled = !busy;
            if (ChkMostrarContra != null) ChkMostrarContra.IsEnabled = !busy;
        }

        private void SetRegisterBusy(bool busy) => BtnRegister.IsEnabled = !busy;

        private void ShowLoginError(string msg)
        {
            LoginErrorMsg.Text = msg;
            LoginErrorBorder.Visibility = Visibility.Visible;
        }

        private void HideLoginMessages()
        {
            LoginErrorBorder.Visibility = Visibility.Collapsed;
            LoginSuccessBorder.Visibility = Visibility.Collapsed;
        }

        private void ShowRegisterError(string msg)
        {
            RegErrorMsg.Text = msg;
            RegErrorBorder.Visibility = Visibility.Visible;
        }

        private void HideRegisterMessages()
        {
            RegErrorBorder.Visibility = Visibility.Collapsed;
            RegSuccessBorder.Visibility = Visibility.Collapsed;
        }

        private void TxtRegPass_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                if (TxtRegPassVisible != null) TxtRegPassVisible.Text = TxtRegPass.Password;
            }
            finally
            {
                _isSyncingPassword = false;
            }

            if (IndicadorContrasena == null) return;
            string pass = TxtRegPass.Password;
            if (string.IsNullOrEmpty(pass))
            {
                IndicadorContrasena.Visibility = Visibility.Collapsed;
                return;
            }
            IndicadorContrasena.Visibility = Visibility.Visible;
            bool tieneNumero = pass.Any(char.IsDigit);

            System.Windows.Media.Color colorFondo, colorTexto;
            if (pass.Length < 6)
            {
                TxtFuerzaContrasena.Text = "Débil";
                TxtConsejosContrasena.Text = "Mínimo 6 caracteres";
                colorFondo = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FDEDEC");
                colorTexto = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#E74C3C");
            }
            else if (!tieneNumero)
            {
                TxtFuerzaContrasena.Text = "Media";
                TxtConsejosContrasena.Text = "Agrega un número para hacerla más segura";
                colorFondo = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#FEF9E7");
                colorTexto = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#F39C12");
            }
            else
            {
                TxtFuerzaContrasena.Text = "Fuerte";
                TxtConsejosContrasena.Text = "¡Contraseña segura!";
                colorFondo = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#EAFAF1");
                colorTexto = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString("#27AE60");
            }
            IndicadorContrasena.Background = new System.Windows.Media.SolidColorBrush(colorFondo);
            TxtFuerzaContrasena.Foreground = new System.Windows.Media.SolidColorBrush(colorTexto);
        }

        private void LimpiarFormulario()
        {
            TxtNombre.Text = TxtApellido.Text = TxtRegUser.Text = TxtCorreo.Text = "";
            TxtRegPass.Clear(); TxtRegPass2.Clear();
            if (TxtRegPassVisible != null) TxtRegPassVisible.Text = "";
            if (TxtRegPass2Visible != null) TxtRegPass2Visible.Text = "";
            CmbCondicion.SelectedIndex = 0; CmbPlan.SelectedIndex = 0;
            foreach (var cb in _materiasCheckboxes) cb.IsChecked = false;
        }

        private void TxtLoginPass_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                TxtLoginPassVisible.Text = TxtLoginPass.Password;
            }
            finally
            {
                _isSyncingPassword = false;
            }
        }

        private void TxtLoginPassVisible_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                TxtLoginPass.Password = TxtLoginPassVisible.Text;
            }
            finally
            {
                _isSyncingPassword = false;
            }
        }

        private void ChkMostrarContra_Checked(object sender, RoutedEventArgs e)
        {
            if (TxtLoginPass == null || TxtLoginPassVisible == null) return;
            TxtLoginPassVisible.Text = TxtLoginPass.Password;
            TxtLoginPass.Visibility = Visibility.Collapsed;
            TxtLoginPassVisible.Visibility = Visibility.Visible;
            TxtLoginPassVisible.Focus();
            if (!string.IsNullOrEmpty(TxtLoginPassVisible.Text))
            {
                TxtLoginPassVisible.SelectionStart = TxtLoginPassVisible.Text.Length;
            }
        }

        private void ChkMostrarContra_Unchecked(object sender, RoutedEventArgs e)
        {
            if (TxtLoginPass == null || TxtLoginPassVisible == null) return;
            TxtLoginPass.Password = TxtLoginPassVisible.Text;
            TxtLoginPassVisible.Visibility = Visibility.Collapsed;
            TxtLoginPass.Visibility = Visibility.Visible;
            TxtLoginPass.Focus();
        }

        private void TxtRegPass2_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                if (TxtRegPass2Visible != null) TxtRegPass2Visible.Text = TxtRegPass2.Password;
            }
            finally
            {
                _isSyncingPassword = false;
            }
        }

        private void TxtRegPass2Visible_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                TxtRegPass2.Password = TxtRegPass2Visible.Text;
            }
            finally
            {
                _isSyncingPassword = false;
            }
        }

        private void TxtRegPassVisible_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSyncingPassword) return;
            _isSyncingPassword = true;
            try
            {
                TxtRegPass.Password = TxtRegPassVisible.Text;
            }
            finally
            {
                _isSyncingPassword = false;
            }
            // Actualizar el indicador de fuerza
            TxtRegPass_PasswordChanged(sender, e);
        }

        private void ChkRegMostrarContra_Checked(object sender, RoutedEventArgs e)
        {
            if (TxtRegPass == null || TxtRegPassVisible == null || TxtRegPass2 == null || TxtRegPass2Visible == null) return;

            TxtRegPassVisible.Text = TxtRegPass.Password;
            TxtRegPass.Visibility = Visibility.Collapsed;
            TxtRegPassVisible.Visibility = Visibility.Visible;

            TxtRegPass2Visible.Text = TxtRegPass2.Password;
            TxtRegPass2.Visibility = Visibility.Collapsed;
            TxtRegPass2Visible.Visibility = Visibility.Visible;

            TxtRegPassVisible.Focus();
            if (!string.IsNullOrEmpty(TxtRegPassVisible.Text))
            {
                TxtRegPassVisible.SelectionStart = TxtRegPassVisible.Text.Length;
            }
        }

        private void ChkRegMostrarContra_Unchecked(object sender, RoutedEventArgs e)
        {
            if (TxtRegPass == null || TxtRegPassVisible == null || TxtRegPass2 == null || TxtRegPass2Visible == null) return;

            TxtRegPass.Password = TxtRegPassVisible.Text;
            TxtRegPassVisible.Visibility = Visibility.Collapsed;
            TxtRegPass.Visibility = Visibility.Visible;

            TxtRegPass2.Password = TxtRegPass2Visible.Text;
            TxtRegPass2Visible.Visibility = Visibility.Collapsed;
            TxtRegPass2.Visibility = Visibility.Visible;

            TxtRegPass.Focus();
        }
    }
}