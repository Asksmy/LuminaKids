using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LuminaKids.Data;
using LuminaKids.Models;
using LuminaKids.Themes;

namespace LuminaKids
{
    public partial class TiendaWindow : Window
    {
        private readonly Usuario _usuario;
        private PerfilEstudiante? _perfil;
        private List<Recompensa> _recompensas = new();
        private string _categoriaActual = "avatar";

        public TiendaWindow(Usuario usuario)
        {
            InitializeComponent();
            _usuario = usuario;
            CargarDatosAsync();
        }

        private void Window_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
                this.DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private async void CargarDatosAsync()
        {
            try
            {
                _perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                TxtSaldo.Text = _perfil?.StarPoints.ToString() ?? "0";
                _recompensas = await DatabaseHelper.GetRecompensasAsync(_usuario.Id);
                MostrarItems();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar tienda: {ex.Message}");
            }
        }

        private void Tab_Checked(object sender, RoutedEventArgs e)
        {
            if (PanelItems == null) return;
            if (sender == TabAvatares) _categoriaActual = "avatar";
            else if (sender == TabTitulos) _categoriaActual = "titulo";
            else if (sender == TabTemas) _categoriaActual = "tema";
            else if (sender == TabCertificados) _categoriaActual = "certificado";
            MostrarItems();
        }

        private void MostrarItems()
        {
            PanelItems.Children.Clear();
            var items = _recompensas.Where(r => r.Categoria == _categoriaActual).ToList();
            int saldo = _perfil?.StarPoints ?? 0;

            foreach (var item in items)
            {
                bool canBuy = saldo >= item.CostoSp && !item.YaCanjeada;
                string btnText; string btnBg; bool btnEnabled;
                if (item.YaCanjeada)
                {
                    btnText = "🎯 Equipar"; btnBg = "#27AE60"; btnEnabled = true;
                }
                else if (saldo >= item.CostoSp)
                {
                    btnText = "🛒 Canjear"; btnBg = "#8E44AD"; btnEnabled = true;
                }
                else
                {
                    btnText = "🔒 Sin saldo"; btnBg = "#CCCCCC"; btnEnabled = false;
                }

                var card = new Border
                {
                    Width = 185, Margin = new Thickness(8), CornerRadius = new CornerRadius(16),
                    Background = Brushes.White,
                    Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.Black, Opacity = 0.06, BlurRadius = 15, ShadowDepth = 3 }
                };

                var sp = new StackPanel();

                // Icon area
                var iconBg = item.YaCanjeada ? "#E8F5E9" : "#F5EEF8";
                var iconBorder = new Border
                {
                    Height = 90, CornerRadius = new CornerRadius(16, 16, 0, 0),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(iconBg)),
                    Child = new TextBlock { Text = LuminaKids.Helpers.IconHelper.GetRecompensaIcon(item.Nombre, item.Categoria, item.Icono), FontFamily = new FontFamily("Segoe UI Emoji"), FontSize = 40, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                sp.Children.Add(iconBorder);

                // Content
                var content = new StackPanel { Margin = new Thickness(12, 10, 12, 12) };
                content.Children.Add(new TextBlock { Text = item.Nombre, FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2d2d2d")), TextWrapping = TextWrapping.Wrap });
                if (!string.IsNullOrEmpty(item.Descripcion))
                    content.Children.Add(new TextBlock { Text = item.Descripcion, FontSize = 11, Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) });

                // Cost
                var costPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 8) };
                costPanel.Children.Add(new TextBlock { Text = "⭐", FontFamily = new FontFamily("Segoe UI Emoji"), FontSize = 14, Margin = new Thickness(0, 0, 4, 0) });
                costPanel.Children.Add(new TextBlock { Text = $"{item.CostoSp} SP", FontSize = 14, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#c77d00")) });
                content.Children.Add(costPanel);

                // Button
                var btn = new Button { Content = btnText, Height = 34, FontSize = 12, FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White, BorderThickness = new Thickness(0), Cursor = System.Windows.Input.Cursors.Hand,
                    IsEnabled = btnEnabled, Tag = item.Id };
                btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(btnBg));
                if (item.YaCanjeada)
                    btn.Click += BtnEquipar_Click;
                else
                    btn.Click += BtnCanjear_Click;
                var btnStyle = new Style(typeof(Border));
                btnStyle.Setters.Add(new Setter(Border.CornerRadiusProperty, new CornerRadius(10)));
                btn.Resources.Add(typeof(Border), btnStyle);
                content.Children.Add(btn);

                sp.Children.Add(content);
                card.Child = sp;
                PanelItems.Children.Add(card);
            }

            if (items.Count == 0)
            {
                PanelItems.Children.Add(new TextBlock { Text = "No hay recompensas en esta categoría aún.", FontSize = 14, Foreground = Brushes.Gray, Margin = new Thickness(20) });
            }
        }

        private async void BtnCanjear_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int idRecompensa)
            {
                var item = _recompensas.FirstOrDefault(r => r.Id == idRecompensa);
                if (item == null) return;

                if (!LuminaDialog.Confirm($"¿Canjear \"{item.Nombre}\" por {item.CostoSp} ⭐ StarPoints?", "Confirmar Canje"))
                    return;

                try
                {
                    int resultado = await DatabaseHelper.CanjearRecompensaAsync(_usuario.Id, idRecompensa);
                    switch (resultado)
                    {
                        case 0:
                            if (item.Categoria == "certificado")
                            {
                                LuminaDialog.Success($"🎉 ¡Felicidades! Has canjeado \"{item.Nombre}\".\nGenerando tu diploma oficial en PDF...", "¡Certificado Obtenido!");
                                
                                string pdfPath = Helpers.CertificateGenerator.GenerateCertificate(_usuario.NombreCompleto, item.Nombre);
                                
                                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                                {
                                    FileName = pdfPath,
                                    UseShellExecute = true
                                });
                            }
                            else
                            {
                                // Auto-equip
                                await DatabaseHelper.EquiparRecompensaAsync(_usuario.Id, idRecompensa);

                                // Si es un tema, aplicarlo INSTANTÁNEAMENTE en toda la app
                                if (item.Categoria == "tema")
                                {
                                    ThemeManager.SetCurrent(item.Valor);
                                }

                                LuminaDialog.Success($"🎉 ¡Felicidades! Has canjeado \"{item.Nombre}\".\n¡Se ha equipado automáticamente!", "¡Recompensa Canjeada!");
                            }
                            CargarDatosAsync();
                            break;
                        case 1:
                            LuminaDialog.Warning("No tienes suficientes StarPoints.", "Sin Saldo");
                            break;
                        case 2:
                            LuminaDialog.Info("Ya canjeaste esta recompensa.", "Ya Canjeado");
                            break;
                        default:
                            LuminaDialog.Error("Error al canjear.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    LuminaDialog.Error($"Error: {ex.Message}");
                }
            }
        }
        private async void BtnEquipar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is int idRecompensa)
            {
                var item = _recompensas.FirstOrDefault(r => r.Id == idRecompensa);
                if (item == null) return;
                try
                {
                    if (item.Categoria == "certificado")
                    {
                        string pdfPath = Helpers.CertificateGenerator.GenerateCertificate(_usuario.NombreCompleto, item.Nombre);
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo { FileName = pdfPath, UseShellExecute = true });
                    }
                    else
                    {
                        await DatabaseHelper.EquiparRecompensaAsync(_usuario.Id, idRecompensa);

                        // Aplicar el tema instantáneamente si es de categoría "tema"
                        if (item.Categoria == "tema")
                        {
                            ThemeManager.SetCurrent(item.Valor);
                        }

                        LuminaDialog.Success($"\u2705 \u00a1{item.Nombre} equipado!", "\u00a1Equipado!");
                    }
                }
                catch (Exception ex)
                {
                    LuminaDialog.Error($"Error: {ex.Message}");
                }
            }
        }
    }
}
