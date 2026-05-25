using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LuminaKids.Data;
using LuminaKids.Models;
using LuminaKids.Themes;

namespace LuminaKids
{
    public partial class PerfilEstudianteWindow : Window
    {
        private readonly Usuario _usuario;
        private readonly bool _esPropietario;

        // Perfil propio del estudiante
        public PerfilEstudianteWindow(Usuario estudiante) : this(estudiante, true) { }

        // Perfil visto por el admin
        public PerfilEstudianteWindow(Usuario estudiante, Usuario admin) : this(estudiante, false) { }

        private PerfilEstudianteWindow(Usuario estudiante, bool esPropietario)
        {
            InitializeComponent();
            _usuario = estudiante;
            _esPropietario = esPropietario;
            PanelAcciones.Visibility = esPropietario ? Visibility.Visible : Visibility.Collapsed;
            CargarDatosAsync();
        }

        private async void CargarDatosAsync()
        {
            try
            {
                TxtNombre.Text = _usuario.NombreCompleto;
                TxtUsuario.Text = $"@{_usuario.NombreUsuario}";
                TxtCorreo.Text = string.IsNullOrEmpty(_usuario.Correo) ? "Sin correo" : _usuario.Correo;
                TxtCondicion.Text = _usuario.Condicion ?? "Sin especificar";
                TxtPlan.Text = _usuario.Plan ?? "Plan Básico";

                var perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                if (perfil != null)
                {
                    // Use same avatar as sidebar: mascot first, then equipped, then condition fallback
                    string avatar = Helpers.IconHelper.GetMascotaAvatar(perfil.TipoMascota, perfil.NivelMascota);
                    if (!string.IsNullOrEmpty(perfil.AvatarActual))
                        avatar = Helpers.IconHelper.GetAvatarActualEmoji(perfil.AvatarActual);
                    TxtAvatarBig.Text = avatar;

                    TxtStarPoints.Text = perfil.StarPoints.ToString();
                    TxtNivel.Text = perfil.NivelMascota.ToString();
                    TxtRacha.Text = $"🔥 {perfil.RachaDias} días";

                    // Historial de puntos
                    TxtPuntosHistoricos.Text = perfil.PuntosHistoricos.ToString();
                    TxtPuntosDisponibles.Text = perfil.StarPoints.ToString();
                    TxtPuntosCanjeados.Text = Math.Max(0, perfil.PuntosCanjeados).ToString();

                    // Personalización activa
                    TxtAvatarEquipado.Text = !string.IsNullOrEmpty(perfil.AvatarActual) ? Helpers.IconHelper.GetAvatarActualEmoji(perfil.AvatarActual) : "👶 (por defecto)";
                    TxtTituloEquipado.Text = !string.IsNullOrEmpty(perfil.TituloActual) ? perfil.TituloActual : "Sin título";
                    if (!string.IsNullOrEmpty(perfil.TemaColor))
                    {
                        try
                        {
                            // Para temas Spicetify (Galaxy, Sky, etc.), usar la paleta del ThemeManager
                            var theme = ThemeManager.Get(perfil.TemaColor);
                            if (theme.Id != "Base" || perfil.TemaColor == "Base")
                            {
                                BorderTemaColor.Background = theme.SidebarBrush;
                            }
                            else if (perfil.TemaColor.StartsWith("#"))
                            {
                                // Hex viejo
                                BorderTemaColor.Background = new SolidColorBrush(
                                    (Color)ColorConverter.ConvertFromString(perfil.TemaColor));
                            }
                            else
                            {
                                BorderTemaColor.Background = ThemeManager.Get("Base").SidebarBrush;
                            }
                        }
                        catch { BorderTemaColor.Background = Brushes.Transparent; }
                    }
                    else BorderTemaColor.Background = Brushes.LightGray;
                }

                var materias = await DatabaseHelper.GetMateriasEstudianteAsync(_usuario.Id);
                TxtMaterias.Text = materias.Count > 0
                    ? string.Join(", ", materias.Select(m => $"{Helpers.IconHelper.GetAreaIcon(m.NombreArea)} {m.NombreArea}"))
                    : "No seleccionadas";

                var xpAreas = await DatabaseHelper.GetXpPorAreaAsync(_usuario.Id);
                foreach (var xa in xpAreas) xa.Icono = Helpers.IconHelper.GetAreaIcon(xa.Area);
                ListaAreasXp.ItemsSource = xpAreas;

                var logros = await DatabaseHelper.GetLogrosEstudianteAsync(_usuario.Id);
                MostrarLogros(logros);

                var historial = await DatabaseHelper.GetHistorialRecienteAsync(_usuario.Id, 25);
                ListaHistorial.ItemsSource = historial.Select(h => new HistorialActividadVM(h)).ToList();
                TxtSinHistorial.Visibility = historial.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                // ===== VISTA PEDAGÓGICA (solo para admin) =====
                // El estudiante NO ve su propio mastery, para no estresarlo.
                // El admin sí porque le sirve para tomar decisiones pedagógicas.
                if (!_esPropietario)
                {
                    PanelVistaPedagogica.Visibility = Visibility.Visible;
                    await CargarVistaPedagogicaAsync();
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar perfil: {ex.Message}");
            }
        }

        /// <summary>
        /// Carga la sección de análisis adaptativo: habilidad por área (sistema simple)
        /// + top 5 conceptos débiles y dominados (BKT). Convierte los datos en
        /// ViewModels listos para el ItemsControl.
        /// </summary>
        private async Task CargarVistaPedagogicaAsync()
        {
            try
            {
                // Habilidades por área
                var habilidades = await DatabaseHelper.GetHabilidadesAsync(_usuario.Id);
                var nombresPorId = await DatabaseHelper.GetAreasMapAsync();

                var listaHab = habilidades
                    .Where(kv => nombresPorId.ContainsKey(kv.Key))
                    .Select(kv => new HabilidadAreaVM(nombresPorId[kv.Key], kv.Value))
                    .OrderByDescending(h => h.Valor)
                    .ToList();
                ListaHabilidades.ItemsSource = listaHab;
                TxtSinHabilidades.Visibility = listaHab.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                // Top conceptos débiles
                var debiles = await DatabaseHelper.GetTopConceptosDebilesAsync(_usuario.Id, 5);
                var listaDebiles = debiles.Select(t => new ConceptoVM(t.concepto, t.area, t.mastery)).ToList();
                ListaConceptosDebiles.ItemsSource = listaDebiles;
                TxtSinDebiles.Visibility = listaDebiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

                // Top conceptos dominados (los hay con mastery > 0.7)
                var dominados = await DatabaseHelper.GetTopConceptosDominadosAsync(_usuario.Id, 5);
                var listaDominados = dominados.Select(t => new ConceptoVM(t.concepto, t.area, t.mastery)).ToList();
                ListaConceptosDominados.ItemsSource = listaDominados;
                TxtSinDominados.Visibility = listaDominados.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            catch
            {
                // Si BKT/Habilidades aún no se han poblado, no mostramos error,
                // simplemente queda con los mensajes vacíos.
            }
        }

        private void MostrarLogros(List<Logro> logros)
        {
            PanelLogros.Children.Clear();
            if (logros.Count == 0)
            {
                PanelLogros.Children.Add(new TextBlock { Text = "Sin logros aún — ¡completa actividades para ganar! 🌟",
                    FontSize = 12, Foreground = Brushes.Gray, TextWrapping = TextWrapping.Wrap });
                return;
            }
            foreach (var logro in logros)
            {
                string icono = Helpers.IconHelper.GetLogroIcon(logro.Nombre);
                var border = new Border
                {
                    Width = 54, Height = 54, CornerRadius = new CornerRadius(12), Margin = new Thickness(3),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF5E6")),
                    BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8B739")),
                    BorderThickness = new Thickness(2), Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = $"🏆 {logro.Nombre}\n{logro.Descripcion}\n+{logro.PuntosReward} ⭐",
                    Child = new TextBlock { Text = icono, FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                };
                PanelLogros.Children.Add(border);
            }
        }

        private static string GetAvatarPorCondicion(string? condicion) => condicion switch
        {
            "Desarrollo tipico" => "👦", "Dislexia leve" or "Dislexia moderada" => "📚",
            "TDAH" => "⚡", "Autismo nivel 1" or "Autismo nivel 2" => "🌟",
            "Sindrome de Down" => "💙", _ => "👶"
        };

        private void BtnTienda_Click(object sender, RoutedEventArgs e)
        {
            if (!_esPropietario) return;
            var w = new TiendaWindow(_usuario);
            w.Owner = this;
            w.ShowDialog();
            CargarDatosAsync(); // Refresh after shopping
        }

        private async void BtnCambiarPass_Click(object sender, RoutedEventArgs e)
        {
            string? actual = Microsoft.VisualBasic.Interaction.InputBox("Ingresa tu contraseña actual:", "Verificar identidad");
            if (string.IsNullOrEmpty(actual)) return;

            bool valida = await DatabaseHelper.VerificarContrasenaAsync(_usuario.Id, actual);
            if (!valida)
            {
                LuminaDialog.Warning("Contraseña actual incorrecta.", "Error");
                return;
            }

            string? nueva = Microsoft.VisualBasic.Interaction.InputBox("Ingresa tu nueva contraseña (mín. 4 caracteres):", "Nueva Contraseña");
            if (string.IsNullOrEmpty(nueva) || nueva.Length < 4)
            {
                LuminaDialog.Warning("La contraseña debe tener al menos 4 caracteres.", "Error");
                return;
            }

            await DatabaseHelper.CambiarContrasenaAsync(_usuario.Id, nueva);
            LuminaDialog.Success("✅ Contraseña actualizada correctamente.", "Éxito");
        }

        private async void BtnReportePadres_Click(object sender, RoutedEventArgs e)
        {
            BtnReportePadres.IsEnabled = false;
            try
            {
                var ruta = await Helpers.ReporteGenerador.GenerarYAbrirReporteAsync(_usuario.Id, _usuario.NombreCompleto);
                if (ruta != null)
                {
                    string msg = $"¡Reporte generado con éxito! Se ha abierto en tu navegador.\nArchivo: {System.IO.Path.GetFileName(ruta)}";

                    if (!Helpers.AppConfig.SmtpEnabled)
                    {
                        msg += "\n\nℹ️ El envío automático por correo electrónico está desactivado.";
                        LuminaDialog.Success(msg, "Reporte Generado");
                    }
                    else if (string.IsNullOrWhiteSpace(_usuario.CorreoPadre))
                    {
                        msg += "\n\n⚠️ No se pudo enviar por correo electrónico porque no has registrado el correo del padre o tutor en tu cuenta.";
                        LuminaDialog.Success(msg, "Reporte Generado");
                    }
                    else
                    {
                        try
                        {
                            string htmlContent = await System.IO.File.ReadAllTextAsync(ruta);
                            bool enviado = await Helpers.ReporteGenerador.EnviarReportePorCorreoAsync(htmlContent, _usuario.CorreoPadre, _usuario.NombreCompleto);
                            if (enviado)
                            {
                                msg += $"\n\n📧 ¡Reporte enviado con éxito al correo del padre/tutor: {_usuario.CorreoPadre}!";
                                LuminaDialog.Success(msg, "Reporte Generado y Enviado");
                            }
                            else
                            {
                                msg += $"\n\n❌ No se pudo enviar el correo electrónico. Por favor verifica los datos de configuración SMTP.";
                                LuminaDialog.Warning(msg, "Error de Envío de Correo");
                            }
                        }
                        catch (Exception mailEx)
                        {
                            msg += $"\n\n❌ Ocurrió un error inesperado al intentar enviar el correo: {mailEx.Message}";
                            LuminaDialog.Warning(msg, "Error de Envío de Correo");
                        }
                    }
                }
                else
                {
                    LuminaDialog.Warning("Aún no hay suficientes actividades o datos para generar un reporte esta semana. ¡Sigue completando actividades!", "Sin Datos Suficientes");
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al generar reporte: {ex.Message}");
            }
            finally
            {
                BtnReportePadres.IsEnabled = true;
            }
        }
    }

    // ============================================================
    //   VIEWMODELS para la Vista Pedagógica
    // ============================================================

    /// <summary>Una fila de habilidad por área para el panel del admin.</summary>
    public class HabilidadAreaVM
    {
        public string Nombre { get; }
        public double Valor { get; }
        public double BarWidth { get; }
        public string Etiqueta { get; }
        public Brush ColorBarra { get; }
        public Brush ColorTexto { get; }

        public HabilidadAreaVM(string nombre, double valor)
        {
            Nombre = nombre;
            Valor = valor;

            // Mapeo lineal: 0.5 → 0% width, 2.0 → 100% width, 1.0 → ~33%
            // (clamp para que no se desborde)
            double pct = Math.Max(0, Math.Min(1.0, (valor - 0.5) / 1.5));
            BarWidth = pct * 280;
            Etiqueta = $"{valor:F2}";

            // Color según rango: < 0.8 rojo, 0.8-1.2 amarillo, > 1.2 verde
            if (valor < 0.8)
            {
                ColorBarra = new SolidColorBrush(Color.FromRgb(0xE7, 0x4C, 0x3C));
                ColorTexto = new SolidColorBrush(Color.FromRgb(0xC0, 0x39, 0x2B));
            }
            else if (valor > 1.2)
            {
                ColorBarra = new SolidColorBrush(Color.FromRgb(0x27, 0xAE, 0x60));
                ColorTexto = new SolidColorBrush(Color.FromRgb(0x1F, 0x7A, 0x3F));
            }
            else
            {
                ColorBarra = new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39));
                ColorTexto = new SolidColorBrush(Color.FromRgb(0x8E, 0x5A, 0x10));
            }
        }
    }

    /// <summary>Una fila de concepto (débil o dominado) para el panel del admin.</summary>
    public class ConceptoVM
    {
        public string Concepto { get; }
        public string Area { get; }
        public double Mastery { get; }
        public string EtiquetaProb { get; }
        public string NumIntentos { get; }

        public ConceptoVM(string concepto, string area, double mastery)
        {
            Concepto = concepto;
            Area = area;
            Mastery = mastery;
            EtiquetaProb = $"{(mastery * 100):F0}%";
            NumIntentos = "";
        }
    }

    /// <summary>Una fila del historial de actividades recientes del estudiante.</summary>
    public class HistorialActividadVM
    {
        public string Nombre { get; }
        public string FechaStr { get; }
        public string PuntajeStr { get; }
        public string PuntosStr { get; }
        public string TiempoStr { get; }

        public HistorialActividadVM(LuminaKids.Models.HistorialActividad h)
        {
            Nombre = h.Nombre;
            FechaStr = h.FechaRealizada.ToString("dd/MM · HH:mm");
            PuntajeStr = h.Puntaje.HasValue ? $"{h.Puntaje}%" : "—";
            PuntosStr = h.PuntosGanados > 0 ? $"+{h.PuntosGanados}⭐" : "—";
            TiempoStr = h.TiempoUsadoSeg.HasValue ? $"{h.TiempoUsadoSeg}s" : "";
        }
    }
}