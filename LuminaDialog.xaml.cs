using System;
using System.Windows;
using System.Windows.Media;

namespace LuminaKids
{
    public enum LuminaDialogType { Info, Success, Error, Warning, Confirm }

    public partial class LuminaDialog : Window
    {
        private bool _result;

        private LuminaDialog() { InitializeComponent(); }

        public static void Info(string message, string title = "Información", Window? owner = null)
            => ShowInternal(message, title, LuminaDialogType.Info, owner);

        public static void Success(string message, string title = "¡Listo!", Window? owner = null)
            => ShowInternal(message, title, LuminaDialogType.Success, owner);

        public static void Error(string message, string title = "Error", Window? owner = null)
            => ShowInternal(message, title, LuminaDialogType.Error, owner);

        public static void Warning(string message, string title = "Atención", Window? owner = null)
            => ShowInternal(message, title, LuminaDialogType.Warning, owner);

        public static bool Confirm(string message, string title = "Confirmar", Window? owner = null)
            => ShowInternal(message, title, LuminaDialogType.Confirm, owner);

        private static bool ShowInternal(string message, string title, LuminaDialogType type, Window? owner)
        {
            var dlg = new LuminaDialog();
            try { dlg.Owner = owner ?? Application.Current?.MainWindow; } catch { }
            dlg.Configure(message, title, type);
            dlg.ShowDialog();
            return dlg._result;
        }

        private void Configure(string message, string title, LuminaDialogType type)
        {
            TxtTitle.Text = title;
            TxtMessage.Text = message;

            Color c1, c2;
            string icon;
            string btnText;

            switch (type)
            {
                case LuminaDialogType.Success:
                    c1 = Color.FromRgb(0x10, 0xB9, 0x81);
                    c2 = Color.FromRgb(0x34, 0xD3, 0x99);
                    icon = "✅"; btnText = "¡Genial!"; break;
                case LuminaDialogType.Error:
                    c1 = Color.FromRgb(0xEF, 0x44, 0x44);
                    c2 = Color.FromRgb(0xF8, 0x71, 0x71);
                    icon = "❌"; btnText = "Entendido"; break;
                case LuminaDialogType.Warning:
                    c1 = Color.FromRgb(0xF5, 0x9E, 0x0B);
                    c2 = Color.FromRgb(0xFC, 0xD3, 0x4D);
                    icon = "⚠️"; btnText = "Entendido"; break;
                case LuminaDialogType.Confirm:
                    c1 = Color.FromRgb(0x8B, 0x5C, 0xF6);
                    c2 = Color.FromRgb(0xA7, 0x8B, 0xFA);
                    icon = "❓"; btnText = "Sí, confirmar";
                    BtnCancel.Visibility = Visibility.Visible; break;
                default: // Info
                    c1 = Color.FromRgb(0x3B, 0x82, 0xF6);
                    c2 = Color.FromRgb(0x60, 0xA5, 0xFA);
                    icon = "ℹ️"; btnText = "Aceptar"; break;
            }

            Strip1.Color = c1; Strip2.Color = c2;
            Icon1.Color = c1; Icon2.Color = c2;
            IconGlow.Color = c1;
            AccentBrush.Color = c1;
            BtnOk.Content = btnText;
            BtnOk.Background = new LinearGradientBrush(c1, c2, 45);
            TxtIcon.Text = icon;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            _result = true;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            _result = false;
            Close();
        }

        // ===== EVENTOS DEL TITLE BAR PERSONALIZADO =====
        private void TitleBar_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
                this.DragMove();
        }

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            _result = false;
            this.Close();
        }
    }
}
