using System;
using System.IO;
using System.Reflection;
using System.Windows;

namespace LuminaKids
{
    public partial class PremiumHtmlGameWindow : Window
    {
        public int PuntajeFinal { get; private set; }
        public int EstrellasGanadas { get; private set; }

        public PremiumHtmlGameWindow()
        {
            InitializeComponent();
        }

        private void TitleBar_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
            {
                DragMove();
            }
        }

        private void BtnLabCuantico_Click(object sender, RoutedEventArgs e)
        {
            CargarJuego("LaboratorioCuantico.html");
        }

        private void BtnConstructorMundos_Click(object sender, RoutedEventArgs e)
        {
            CargarJuego("ConstructorDeMundos.html");
        }

        private void BtnDefensorEspacial_Click(object sender, RoutedEventArgs e)
        {
            var win = new PremiumGameWindow();
            win.Owner = this;
            if (win.ShowDialog() == true)
            {
                PuntajeFinal = win.PuntajeFinal;
                EstrellasGanadas = win.EstrellasGanadas;
                DialogResult = true;
                Close();
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private async void CargarJuego(string htmlFile)
        {
            PanelSelector.Visibility = Visibility.Collapsed;
            PanelJuego.Visibility = Visibility.Visible;
            await Browser.EnsureCoreWebView2Async(null);

            string filePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Games", htmlFile);
            if (!File.Exists(filePath))
                filePath = Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "Assets", "Games", htmlFile);

            Browser.CoreWebView2.Navigate(new Uri(filePath).AbsoluteUri);
            Browser.CoreWebView2.WebMessageReceived += Browser_WebMessageReceived;
        }

        private void Browser_WebMessageReceived(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string json = e.TryGetWebMessageAsString();
                var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("score", out var scoreProp))
                {
                    int score = scoreProp.GetInt32();
                    // Premium da más recompensa
                    PuntajeFinal = (int)Math.Round(score * 1.5);        // XP con multiplicador 1.5x
                    EstrellasGanadas = (int)Math.Round(score * 0.25);   // StarPoints
                    Dispatcher.Invoke(() =>
                    {
                        DialogResult = true;
                        Close();
                    });
                }
            }
            catch { }
        }
    }
}
