using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LuminaKids.Data;
using LuminaKids.Helpers;
using LuminaKids.Models;
using LuminaKids.Controls;
using LuminaKids.Themes;
namespace LuminaKids
{
    public partial class MainStudentWindow : Window
    {
        // Antes era 'static': si el usuario A veía su dialog de racha y luego
        // el usuario B entraba en la misma sesión de la app, el flag seguía
        // en true y B nunca veía su propio dialog. Ahora es por instancia.
        private bool _rachaMostrada = false;
        private static readonly HashSet<int> _tier2BannerShownFor = new();
        private readonly Usuario _usuario;
        private PerfilEstudiante? _perfil;
        private List<AreaAprendizaje> _areas = new();
        private List<MateriaEstudiante> _materias = new();
        private List<Actividad> _todasActividades = new();
        private MediaPlayer _mediaPlayer = new MediaPlayer();
        // Track which view is active so we can restore after closing dialogs
        private string _vistaActual = "Inicio";

        // Tipos considerados "juegos" vs "tareas teóricas"
        private static readonly HashSet<string> TiposJuego = new(StringComparer.OrdinalIgnoreCase)
            { "Rompecabezas", "Memoria", "Motricidad", "Juego de Rol" };
        private static readonly HashSet<string> TiposTarea = new(StringComparer.OrdinalIgnoreCase)
            { "Calculo", "Cálculo", "Logica", "Lógica", "Lectura", "Reconocimiento emocional" };

        // Handler guardado para poder desuscribirnos al cerrar la ventana.
        // Sin esto teníamos un memory leak: cada login dejaba un handler vivo.
        private EventHandler? _themeChangedHandler;

        public MainStudentWindow(Usuario usuario)
        {
            InitializeComponent();
            _usuario = usuario;

            // Suscripción con referencia guardada (para poder desuscribirnos al cerrar)
            _themeChangedHandler = (s, e) => Dispatcher.Invoke(ApplyCurrentTheme);
            ThemeManager.ThemeChanged += _themeChangedHandler;

            // Al cerrar la ventana: desuscribirse + parar la música.
            // Antes la música seguía sonando después del logout porque MediaPlayer no se tocaba.
            Closed += (s, e) =>
            {
                if (_themeChangedHandler != null)
                    ThemeManager.ThemeChanged -= _themeChangedHandler;
                try
                {
                    _mediaPlayer.Stop();
                    _mediaPlayer.Close();
                }
                catch { }
            };

            CargarDatosAsync();
        }

        // ===== EVENTOS DEL TITLE BAR PERSONALIZADO =====
        private void TitleBar_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
                this.DragMove();
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            this.WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            if (this.WindowState == WindowState.Maximized)
            {
                this.WindowState = WindowState.Normal;
            }
            else
            {
                this.WindowState = WindowState.Maximized;
            }
        }

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private async void CargarDatosAsync()
        {
            try
            {
                TxtNombreCompleto.Text = _usuario.NombreCompleto;
                TxtNivelGrado.Text = "✨ Cargando...";

                // Mostrar banner de pago si aplica
                BannerPago.Visibility = _usuario.RequierePago ? Visibility.Visible : Visibility.Collapsed;

                double multiplicador = await DatabaseHelper.GetMultiplicadorEventoActivoAsync();
                if (multiplicador > 1.0)
                {
                    BannerEvento.Visibility = Visibility.Visible;
                    TxtBannerEvento.Text = $"¡Recibe x{multiplicador} de XP y Puntos en todas las actividades durante esta hora!";
                }
                else
                {
                    BannerEvento.Visibility = Visibility.Collapsed;
                }

                _perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                
                // Fix racha on every login
                await DatabaseHelper.FixRachaAsync(_usuario.Id);
                // Re-read perfil after racha fix
                _perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                
                if (_perfil != null)
                {
                    // Avatar mostrado en el sidebar:
                    //   1) Si el estudiante equipó un avatar de la tienda, ese gana.
                    //   2) Si no, mostramos la mascota según evolución.
                    // La mascota grande de la Zona de Calma / Pase queda manejada aparte.
                    if (!string.IsNullOrEmpty(_perfil.AvatarActual))
                        TxtAvatar.Text = IconHelper.GetAvatarActualEmoji(_perfil.AvatarActual);
                    else
                        TxtAvatar.Text = IconHelper.GetMascotaAvatar(_perfil.TipoMascota, _perfil.NivelMascota);

                    // Sync nivel_mascota in DB so ranking and other queries stay accurate
                    _ = DatabaseHelper.SaveNivelMascotaAsync(_perfil.IdUsuario, _perfil.NivelMascota, _perfil.TipoMascota);

                    UpdateXpBar(_perfil.StarPoints, _perfil.ExperienciaXp);

                    // Recompensas de racha
                    if (!_rachaMostrada && (_perfil.RachaDias == 3 || _perfil.RachaDias == 7 || _perfil.RachaDias == 14 || _perfil.RachaDias == 30))
                    {
                        _rachaMostrada = true;
                        _ = Dispatcher.InvokeAsync(() => {
                            var dialog = new RachaRewardDialog(_perfil.RachaDias);
                            dialog.ShowDialog();
                        });
                    }

                    // Mostrar el título equipado (limpiar el TextBlock si no hay título)
                    TxtTituloActivo.Text = !string.IsNullOrEmpty(_perfil.TituloActual)
                        ? $"✨ {_perfil.TituloActual}"
                        : "";
                    // ===== Aplicación de tema =====
                    if (!string.IsNullOrEmpty(_perfil.TemaColor))
                    {
                        try
                        {
                            ThemeManager.SetCurrent(_perfil.TemaColor);
                            ApplyCurrentTheme();
                        }
                        catch { }
                    }
                    else
                    {
                        ThemeManager.SetCurrent("Base");
                        ApplyCurrentTheme();
                    }
                }

                _materias = await DatabaseHelper.GetMateriasEstudianteAsync(_usuario.Id);
                _areas = await DatabaseHelper.GetAreasAprendizajeAsync();
                
                // Cargar actividades
                _todasActividades = _materias.Count > 0
                    ? await DatabaseHelper.GetActividadesPorMateriasAsync(_usuario.Id)
                    : await DatabaseHelper.GetActividadesAsync();

                // Generar botones de materias dinámicamente en el menú lateral
                CargarMenuMaterias();

                // Cargar Misiones Diarias y Popups
                await CargarMisionesYNotificacionesAsync();

                // Auto-seed del catálogo de conceptos (BKT). Idempotente: solo crea
                // datos la primera vez, después es no-op. Defensivo: si falla, el
                // sistema sigue funcionando con dificultad adaptativa por área.
                _ = Task.Run(() => DatabaseHelper.SeedConceptosSiHaceFaltaAsync());

                // ===== EVALUACIÓN DIAGNÓSTICA INICIAL =====
                // Si el estudiante nunca ha completado el diagnóstico, lo lanzamos.
                try
                {
                    bool necesita = await DatabaseHelper.NecesitaDiagnosticoAsync(_usuario.Id);
                    if (necesita)
                    {
                        var diagWin = new DiagnosticoInicialWindow(_usuario);
                        diagWin.Owner = this;
                        diagWin.ShowDialog();
                        // Re-read perfil after diagnostic may have adjusted BKT
                        _perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                    }
                }
                catch (Exception exDiag)
                {
                    System.Diagnostics.Debug.WriteLine($"Diagnóstico omitido: {exDiag.Message}");
                }

                // Mostrar vista Inicio por defecto
                await MostrarVistaInicio();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar datos: {ex.Message}");
            }
        }

        // ===== MENÚ DINÁMICO DE MATERIAS =====
        private void CargarMenuMaterias()
        {
            PanelMateriasMenu.Items.Clear();
            var areasDisponibles = _areas;
            if (_materias.Count > 0)
                areasDisponibles = _areas.Where(a => _materias.Any(m => m.IdArea == a.Id)).ToList();

            foreach (var area in areasDisponibles)
            {
                var rb = new RadioButton
                {
                    Content = area.Nombre,
                    Tag = area.Icono,
                    Style = (Style)FindResource("MenuButtonStyle"),
                    Cursor = Cursors.Hand,
                    GroupName = "MenuSidebar" // Same group as sidebar buttons
                };
                rb.Checked += (s, e) => FiltrarPorMateria(area);
                PanelMateriasMenu.Items.Add(rb);
            }
        }

        private async Task CargarMisionesYNotificacionesAsync()
        {
            try
            {
                var misiones = await DatabaseHelper.ObtenerOGenerarMisionesDiariasAsync(_usuario.Id);
                ListaMisiones.ItemsSource = misiones;

                // Recordatorios de inactividad: si el estudiante dejó áreas sin tocar
                // por 5+ días, generamos hasta 2 notificaciones amistosas con +10 SP de regalo.
                // Anti-spam interno: nunca crea duplicados (chequea últimos 5 días).
                await DatabaseHelper.GenerarRecordatoriosInactividadAsync(_usuario.Id);

                var notifs = await DatabaseHelper.ObtenerNotificacionesNoLeidasAsync(_usuario.Id);
                if (notifs.Count > 0)
                {
                    var notif = notifs.First(); // Mostrar la más antigua
                    TxtNotificacionMensaje.Text = notif.Mensaje;
                    TxtNotificacionPuntos.Text = $"+{notif.PuntosRegalo} ⭐";
                    TxtNotificacionPuntos.Visibility = notif.PuntosRegalo > 0 ? Visibility.Visible : Visibility.Collapsed;
                    PopupNotificacion.Tag = notif;
                    PopupNotificacion.Visibility = Visibility.Visible;
                }

                // ===== RULETA DIARIA =====
                // Gate ahora en BD (antes era archivo local en %APPDATA% que el usuario podía borrar).
                // Y se marca como "usada" DENTRO de la propia ruleta al girar exitosamente,
                // no aquí al solo mostrar el dialog (así si el niño cierra sin girar, sigue disponible).
                bool yaUso = await DatabaseHelper.YaUsoRuletaHoyAsync(_usuario.Id);
                if (!yaUso)
                {
                    _ = Dispatcher.InvokeAsync(() => {
                        var w = new RuletaDiariaWindow(_usuario);
                        w.Owner = this;
                        w.ShowDialog();
                        CargarDatosAsync();
                    });
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar misiones/notificaciones: {ex.Message}");
            }
        }

        private async void BtnCerrarNotificacion_Click(object sender, RoutedEventArgs e)
        {
            if (PopupNotificacion.Tag is NotificacionEstudiante notif)
            {
                PopupNotificacion.Visibility = Visibility.Collapsed;
                try
                {
                    await DatabaseHelper.MarcarNotificacionLeidaAsync(notif.Id, _usuario.Id, notif.PuntosRegalo);
                    CargarDatosAsync(); // Recargar datos para actualizar la barra superior y misiones
                }
                catch { }
            }
        }

        // ===== CAMBIO DE VISTAS =====
        private void OcultarTodosLosPaneles()
        {
            if (PanelInicio == null) return; // Called during InitializeComponent, panels don't exist yet
            PanelInicio.Visibility = Visibility.Collapsed;
            PanelLogros.Visibility = Visibility.Collapsed;
            PanelReportes.Visibility = Visibility.Collapsed;
            if (PanelZonaCalma != null) PanelZonaCalma.Visibility = Visibility.Collapsed;
            if (PanelMateriasCards != null) PanelMateriasCards.Visibility = Visibility.Collapsed;
            if (PanelMascotaGuia != null) PanelMascotaGuia.Visibility = Visibility.Collapsed;
            if (PanelMiPlan != null) PanelMiPlan.Visibility = Visibility.Collapsed;
        }

        private bool EsActividadDesbloqueada(Actividad act)
        {
            bool esPremiumOBecado = _usuario.Plan == "Premium" || _usuario.Plan == "Becado" || _usuario.PrecioPlan == 0;
            
            // Usuarios básicos o con deudas solo pueden jugar Principiante
            if (!esPremiumOBecado || _usuario.RequierePago)
            {
                if (act.Nivel.Contains("Intermedio", StringComparison.OrdinalIgnoreCase) || 
                    act.Nivel.Contains("Avanzado", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        private async Task MostrarVistaInicio()
        {
            _vistaActual = "Inicio";
            OcultarTodosLosPaneles();
            if (PanelInicio == null) return;

            PanelInicio.Visibility = Visibility.Visible;
            if (PanelMisiones != null) PanelMisiones.Visibility = Visibility.Visible;
            if (PanelRutaAventura != null) PanelRutaAventura.Visibility = Visibility.Visible;
            PanelHeaderJuegos.Visibility = Visibility.Collapsed;
            PanelHeaderTareas.Visibility = Visibility.Collapsed;
            ListaJuegos.Visibility = Visibility.Collapsed;
            ListaTareas.Visibility = Visibility.Collapsed;
            
            bool esPremiumOBecado = _usuario.Plan != null && (_usuario.Plan.Contains("Premium") || _usuario.Plan.Contains("Becado"));
            if (PanelPremiumGame != null)
                PanelPremiumGame.Visibility = esPremiumOBecado && !_usuario.RequierePago ? Visibility.Visible : Visibility.Collapsed;
            
            TxtHeaderIcon.Text = "🗺️";
            TxtHeaderTitle.Text = "Tu Aventura de Hoy";
            TxtSubtitulo.Text = "¡Sigue el camino para ganar estrellas!";

            // Mascota Guía Dinámica
            if (PanelMascotaGuia != null)
            {
                PanelMascotaGuia.Visibility = Visibility.Visible;
                string mascotaEmoji = IconHelper.GetMascotaAvatar(_perfil?.TipoMascota ?? "Dragon", _perfil?.NivelMascota ?? 1);
                TxtMascotaGuia.Text = mascotaEmoji;

                int hora = DateTime.Now.Hour;
                string saludo;
                if (hora < 12) saludo = $"☀️ ¡Buenos días, {_usuario.Nombre}!";
                else if (hora < 18) saludo = $"🌤️ ¡Buenas tardes, {_usuario.Nombre}!";
                else saludo = $"🌙 ¡Buenas noches, {_usuario.Nombre}!";
                TxtMascotaSaludo.Text = saludo;

                // Consejo contextual basado en condición y progreso
                var consejos = new List<string>();
                
                if (_usuario.FechaRegistro.Date == DateTime.Today)
                {
                    consejos.Add($"🎉 ¡¡Bienvenido a Lumina Kids, {_usuario.Nombre}!!");
                }
                else
                {
                    string condicion = (_usuario.Condicion ?? "").ToLower();
                    if (condicion.Contains("tdah"))
                        consejos.Add("💡 Recuerda: sesiones cortas de 10 min con pausas te ayudarán a concentrarte mejor.");
                    else if (condicion.Contains("dislexia"))
                        consejos.Add("📖 Tip: tómate tu tiempo leyendo cada pregunta. ¡No hay prisa!");
                    else if (condicion.Contains("autismo") || condicion.Contains("tea"))
                        consejos.Add("🧩 Hoy seguiremos la misma rutina de siempre. ¡Tú puedes!");
                    
                    if (_perfil != null && _perfil.RachaDias >= 3)
                        consejos.Add($"🔥 ¡Llevas {_perfil.RachaDias} días seguidos! ¡No rompas la racha!");
                    
                    if (_usuario.Plan == "Premium" && _usuario.Pagado)
                        consejos.Add("💎 Recuerda que ganas +50% puntos extra por ser Premium.");
                }

                // ===== CONSEJO ADAPTATIVO =====
                // Si el sistema detecta que el estudiante tiene una habilidad baja
                // en un área (< 0.95), le ofrece practicar esa área específica.
                // Esto materializa para el niño el sistema de dificultad adaptativa.
                try
                {
                    var debil = await DatabaseHelper.GetAreaMasDebilAsync(_usuario.Id);
                    if (debil.HasValue)
                    {
                        string areaDebil = debil.Value.area;
                        string emojiArea = areaDebil.ToLowerInvariant() switch
                        {
                            var n when n.Contains("matem") => "🔢",
                            var n when n.Contains("lectur") || n.Contains("lengu") => "📖",
                            var n when n.Contains("cienc") => "🔬",
                            var n when n.Contains("art") => "🎨",
                            _ => "✨"
                        };
                        consejos.Add($"{emojiArea} Vamos a reforzar {areaDebil} hoy. Tengo ejercicios fáciles para ti.");
                    }
                }
                catch { }

                if (consejos.Count == 0)
                    consejos.Add("🌟 Cada actividad que completes te acerca a evolucionar tu mascota. ¡Vamos!");

                TxtMascotaConsejo.Text = consejos[new Random().Next(consejos.Count)];
            }

            // ===== CAMINO DE AVENTURA DIARIO CON ESCALADO PROGRESIVO =====
            // La ruta se renueva cada día. Solo cuentan como "completadas" las
            // hechas HOY. La dificultad escala con el nivel de mascota Y la racha.
            int nivelMascota = _perfil?.NivelMascota ?? 1;
            int racha = _perfil?.RachaDias ?? 0;

            // Semilla determinista del día → mismas 6 actividades durante todo el día
            DateTime hoy = DateTime.Today;
            int seedDia = hoy.Year * 10000 + hoy.Month * 100 + hoy.Day + _usuario.Id;
            var rndDia = new Random(seedDia);

            // Tier de dificultad efectivo: mascota + racha sumados, con techo en 3
            // Nivel mascota 1-2 → empieza Principiante
            // Cada 3 días de racha sube un nivel hasta llegar a Avanzado
            int tierEfectivo = 1; // 1=Principiante, 2=Intermedio, 3=Avanzado
            if (nivelMascota >= 6 || racha >= 14) tierEfectivo = 3;
            else if (nivelMascota >= 3 || racha >= 6) tierEfectivo = 2;

            // Premium/Becado puede acceder a niveles más altos; usuarios libres limitados
            bool esPremOBecado = _usuario.Plan != null && (_usuario.Plan.Contains("Premium") || _usuario.Plan.Contains("Becado"));
            if (!esPremOBecado || _usuario.RequierePago)
            {
                // FIX 7: Desbloqueo condicional de Tier 2 para tier gratuito
                bool desbloqueaTier2 = racha >= 10 && nivelMascota >= 5;
                if (desbloqueaTier2)
                {
                    tierEfectivo = Math.Min(tierEfectivo, 2);
                    
                    // Mostrar diálogo motivador único por sesión de usuario
                    if (!_tier2BannerShownFor.Contains(_usuario.Id))
                    {
                        _tier2BannerShownFor.Add(_usuario.Id);
                        LuminaDialog.Success(
                            "🎉 ¡Logro Increíble! 🎉\n\nTu racha de 10+ días y mascota de Nivel 5+ te han desbloqueado el Tier 2 (Nivel Intermedio) de forma gratuita. ¡Sigue así, supercampeón!", 
                            "¡Tier 2 Desbloqueado!"
                        );
                    }
                }
                else
                {
                    tierEfectivo = Math.Min(tierEfectivo, 1);
                }
            }

            string nivelObjetivo = tierEfectivo switch
            {
                3 => "Avanzado",
                2 => "Intermedio",
                _ => "Principiante"
            };

            // Pool de candidatas filtradas por nivel objetivo
            var pool = _todasActividades.Where(a =>
                a.Nivel.Contains(nivelObjetivo, StringComparison.OrdinalIgnoreCase)).ToList();

            // Si no hay suficientes en el nivel objetivo, mezcla con el inmediato inferior
            if (pool.Count < 6)
            {
                string nivelBack = tierEfectivo == 3 ? "Intermedio" : "Principiante";
                var extras = _todasActividades.Where(a =>
                    a.Nivel.Contains(nivelBack, StringComparison.OrdinalIgnoreCase)).ToList();
                pool.AddRange(extras);
            }
            if (pool.Count < 6) pool = _todasActividades.ToList();

            // ===== BKT: Duplicar peso de áreas débiles para refuerzo =====
            HashSet<int> areasDebiles;
            try
            {
                areasDebiles = new HashSet<int>(await DatabaseHelper.GetIdAreasConceptosDebilesAsync(_usuario.Id));
            }
            catch { areasDebiles = new HashSet<int>(); }

            // Duplicar las actividades de áreas débiles en el pool para que tengan el doble de probabilidad
            if (areasDebiles.Count > 0)
            {
                var refuerzo = pool.Where(a => areasDebiles.Contains(a.IdArea)).ToList();
                pool.AddRange(refuerzo); // duplica el peso
            }

            // Selección DETERMINISTA del día (mismas 6 todo el día, diferentes al día siguiente)
            var recomendadas = pool.OrderBy(_ => rndDia.Next()).Take(6).ToList();

            // Solo cuenta como "completada" si la hizo HOY (reset diario)
            var historial = await DatabaseHelper.GetHistorialRecienteAsync(_usuario.Id, 200);
            var idsCompletadosHoy = new HashSet<int>(
                historial.Where(h => h.FechaRealizada.Date == hoy).Select(h => h.IdActividad));

            var nodos = new List<NodoRutaViewModel>();
            bool allPreviousCompletadas = true; // La primera siempre desbloqueada

            for (int i = 0; i < recomendadas.Count; i++)
            {
                bool completadaActual = idsCompletadosHoy.Contains(recomendadas[i].Id);
                bool completada = allPreviousCompletadas && completadaActual;
                bool desbloqueada = allPreviousCompletadas && EsActividadDesbloqueada(recomendadas[i]);
                var jvm = new JuegoViewModel(recomendadas[i], desbloqueada);
                bool esRefuerzo = areasDebiles.Contains(recomendadas[i].IdArea);
                nodos.Add(new NodoRutaViewModel
                {
                    JuegoVM = jvm,
                    Indice = i,
                    ColumnaActividad = (i % 2 == 0) ? 0 : 2,
                    ColumnaEtiqueta = (i % 2 == 0) ? 2 : 0,
                    EsActual = desbloqueada && !completada,
                    Completada = completada,
                    LineaCompletada = allPreviousCompletadas && completada,
                    EsRefuerzo = esRefuerzo
                });
                allPreviousCompletadas = allPreviousCompletadas && completadaActual;
            }
            ListaRutaAventura.ItemsSource = nodos;

            // ===== ACTUALIZAR PROGRESO DEL CAMINO =====
            int totalNodos   = nodos.Count;
            int completadas  = nodos.Count(n => n.Completada);
            double pctCamino = totalNodos > 0 ? (double)completadas / totalNodos : 0;
            int pctInt       = (int)Math.Round(pctCamino * 100);

            // Badge numérico junto al título del camino
            if (TxtCaminoProgreso != null)
                TxtCaminoProgreso.Text = $"{completadas} / {totalNodos}";

            // ProgressBar nativo — sólo necesita Value y Maximum
            if (ProgresoCamino != null)
            {
                ProgresoCamino.Maximum = totalNodos;
                ProgresoCamino.Value   = completadas;
            }

            if (TxtCaminoPctMain != null)
            {
                TxtCaminoPctMain.Text = completadas == totalNodos && totalNodos > 0
                    ? "🎉 ¡Camino completado! ¡Excelente trabajo!"
                    : $"{pctInt}% completado · {completadas} de {totalNodos} actividades";
            }

            // Barra pequeña del sidebar (200px máx)
            double barAnchoSidebar = Math.Max(0, pctCamino * 200);
            if (BarXpFill  != null) BarXpFill.Width = barAnchoSidebar;
            if (TxtXp      != null) TxtXp.Text      = $"{completadas}/{totalNodos} actividades";
            if (TxtCaminoPct != null) TxtCaminoPct.Text = $"{pctInt}%";

            // Indicador del nivel del día en el subtítulo
            string emojiTier = tierEfectivo == 3 ? "🔥🔥🔥" : (tierEfectivo == 2 ? "🔥🔥" : "🌱");
            TxtSubtitulo.Text = $"¡Sigue el camino para ganar estrellas! {emojiTier} Hoy: {nivelObjetivo}";

            await CargarRankingAsync();
        }

        private async void MostrarVistaJuegos()
        {
            _vistaActual = "Juegos";
            OcultarTodosLosPaneles();
            if (PanelInicio == null) return;
            PanelInicio.Visibility = Visibility.Visible;
            if (PanelMisiones != null) PanelMisiones.Visibility = Visibility.Collapsed;
            if (PanelRutaAventura != null) PanelRutaAventura.Visibility = Visibility.Collapsed;
            PanelHeaderJuegos.Visibility = Visibility.Visible;
            PanelHeaderTareas.Visibility = Visibility.Collapsed;
            ListaTareas.Visibility = Visibility.Collapsed;
            ListaJuegos.Visibility = Visibility.Visible;

            TxtHeaderIcon.Text = "🎮";
            TxtHeaderTitle.Text = "Juegos de Aprendizaje";

            // Sistema BKT: pedimos al motor que nos diga qué actividades cubrirían
            // los conceptos más débiles del estudiante. Las ponemos AL PRINCIPIO.
            HashSet<int> recomendadas = new();
            try
            {
                var ids = await DatabaseHelper.GetActividadesRecomendadasBktAsync(_usuario.Id, tope: 8);
                recomendadas = new HashSet<int>(ids);
            }
            catch { }

            var filtradas = _todasActividades
                .Where(a => TiposJuego.Contains(a.Tipo))
                .OrderByDescending(a => recomendadas.Contains(a.Id))   // recomendadas primero
                .ThenBy(a => a.Nombre)
                .Select(a => new JuegoViewModel(a, EsActividadDesbloqueada(a))).ToList();
            ListaJuegos.ItemsSource = filtradas;

            string sufijo = recomendadas.Count > 0 ? " · ⚡ Hay actividades recomendadas para ti al inicio" : "";
            TxtSubtitulo.Text = $"¡Aprende jugando! - {filtradas.Count} juegos disponibles{sufijo}";
        }

        private async void MostrarVistaTareas()
        {
            _vistaActual = "Tareas";
            OcultarTodosLosPaneles();
            if (PanelInicio == null) return;
            PanelInicio.Visibility = Visibility.Visible;
            if (PanelMisiones != null) PanelMisiones.Visibility = Visibility.Collapsed;
            if (PanelRutaAventura != null) PanelRutaAventura.Visibility = Visibility.Collapsed;
            PanelHeaderJuegos.Visibility = Visibility.Collapsed;
            PanelHeaderTareas.Visibility = Visibility.Visible;
            ListaJuegos.Visibility = Visibility.Collapsed;
            ListaTareas.Visibility = Visibility.Visible;

            TxtHeaderIcon.Text = "✅";
            TxtHeaderTitle.Text = "Tareas y Actividades Teóricas";

            // Mismo principio: BKT prioriza tareas que cubran conceptos débiles.
            HashSet<int> recomendadas = new();
            try
            {
                var ids = await DatabaseHelper.GetActividadesRecomendadasBktAsync(_usuario.Id, tope: 8);
                recomendadas = new HashSet<int>(ids);
            }
            catch { }

            var filtradas = _todasActividades
                .Where(a => TiposTarea.Contains(a.Tipo))
                .OrderByDescending(a => recomendadas.Contains(a.Id))
                .ThenBy(a => a.Nombre)
                .Select(a => new JuegoViewModel(a, EsActividadDesbloqueada(a))).ToList();
            ListaTareas.ItemsSource = filtradas;

            string sufijo = recomendadas.Count > 0 ? " · ⚡ Tienes prácticas recomendadas al inicio" : "";
            TxtSubtitulo.Text = $"¡Practica y aprende! - {filtradas.Count} actividades teóricas{sufijo}";
        }

        private async void MostrarVistaMaterias()
        {
            _vistaActual = "Materias";
            OcultarTodosLosPaneles();
            if (PanelInicio == null) return;
            PanelInicio.Visibility = Visibility.Visible;
            if (PanelMisiones != null) PanelMisiones.Visibility = Visibility.Collapsed;
            if (PanelRutaAventura != null) PanelRutaAventura.Visibility = Visibility.Collapsed;
            PanelHeaderJuegos.Visibility = Visibility.Collapsed;
            PanelHeaderTareas.Visibility = Visibility.Collapsed;
            ListaJuegos.Visibility = Visibility.Collapsed;
            ListaTareas.Visibility = Visibility.Collapsed;
            TxtHeaderIcon.Text = "📚";
            TxtHeaderTitle.Text = "Mis Materias";
            TxtSubtitulo.Text = "Tu progreso personalizado por materia";

            // Build unique "Mis Materias" panel with per-subject progress cards
            try
            {
                var progreso = await DatabaseHelper.GetProgresoMateriasDetalladoAsync(_usuario.Id);
                
                // Clear any previous materias cards
                PanelMateriasCards.Children.Clear();
                PanelMateriasCards.Visibility = Visibility.Visible;

                string[] gradientColors = { "#7078E0", "#85C1E9", "#B1D494", "#E388B2", "#8CB4E6", "#FF9F7A" };
                int colorIdx = 0;

                foreach (var (area, icono, juegosCompletados, juegosTotal, tareasCompletados, tareasTotal, xp) in progreso)
                {
                    string colorHex = gradientColors[colorIdx % gradientColors.Length];
                    colorIdx++;
                    int total = juegosTotal + tareasTotal;
                    int completadas = juegosCompletados + tareasCompletados;
                    double pct = total > 0 ? (double)completadas / total : 0;
                    string estado = pct >= 1.0 ? "✅ Completada" : pct >= 0.5 ? "📈 En progreso" : "🌱 Comenzando";
                    
                    // Medallas y trofeos dinámicos en el badge de nivel
                    string medalSymbol = pct >= 1.0 ? "🏆" : pct >= 0.5 ? "🥈" : "🥉";
                    string nivel = xp >= 100 ? $"{medalSymbol} Experto" : xp >= 30 ? $"{medalSymbol} Intermedio" : $"{medalSymbol} Principiante";

                    // Create subject card
                    var card = new Border
                    {
                        CornerRadius = new CornerRadius(16),
                        Padding = new Thickness(20),
                        Margin = new Thickness(0, 0, 0, 14),
                        Background = Brushes.White,
                    };
                    
                    var shadow = new System.Windows.Media.Effects.DropShadowEffect
                    {
                        Color = (Color)ColorConverter.ConvertFromString(colorHex),
                        Opacity = 0.15, BlurRadius = 20, ShadowDepth = 3
                    };
                    card.Effect = shadow;

                    // Micro-interacciones y animación hover 3D
                    var translate = new TranslateTransform();
                    card.RenderTransform = translate;
                    
                    card.MouseEnter += (s, ev) =>
                    {
                        var animY = new System.Windows.Media.Animation.DoubleAnimation(-4, TimeSpan.FromMilliseconds(150));
                        var animBlur = new System.Windows.Media.Animation.DoubleAnimation(28, TimeSpan.FromMilliseconds(150));
                        var animOpacity = new System.Windows.Media.Animation.DoubleAnimation(0.3, TimeSpan.FromMilliseconds(150));
                        
                        translate.BeginAnimation(TranslateTransform.YProperty, animY);
                        shadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, animBlur);
                        shadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, animOpacity);
                    };
                    card.MouseLeave += (s, ev) =>
                    {
                        var animY = new System.Windows.Media.Animation.DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
                        var animBlur = new System.Windows.Media.Animation.DoubleAnimation(20, TimeSpan.FromMilliseconds(150));
                        var animOpacity = new System.Windows.Media.Animation.DoubleAnimation(0.15, TimeSpan.FromMilliseconds(150));
                        
                        translate.BeginAnimation(TranslateTransform.YProperty, animY);
                        shadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, animBlur);
                        shadow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, animOpacity);
                    };

                    var mainGrid = new Grid();
                    mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
                    mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
                    mainGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(130) });

                    // Icon circle
                    var iconBorder = new Border
                    {
                        Width = 56, Height = 56, CornerRadius = new CornerRadius(28),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)) { Opacity = 0.15 },
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    iconBorder.Child = new TextBlock
                    {
                        Text = icono, FontSize = 28,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(iconBorder, 0);
                    mainGrid.Children.Add(iconBorder);

                    // Middle section: Name, level, state, progress bar, breakdowns
                    var midPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
                    
                    var headerPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                    headerPanel.Children.Add(new TextBlock
                    {
                        Text = area, FontSize = 17, FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2d2d2d")),
                        VerticalAlignment = VerticalAlignment.Center
                    });
                    
                    var domainBadge = new Border
                    {
                        CornerRadius = new CornerRadius(10),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)) { Opacity = 0.1 },
                        BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)),
                        BorderThickness = new Thickness(1),
                        Padding = new Thickness(8, 2, 8, 2),
                        Margin = new Thickness(10, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                    domainBadge.Child = new TextBlock
                    {
                        Text = nivel, FontSize = 10, FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex))
                    };
                    headerPanel.Children.Add(domainBadge);
                    midPanel.Children.Add(headerPanel);

                    midPanel.Children.Add(new TextBlock
                    {
                        Text = $"{estado}", FontSize = 11,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#666")),
                        Margin = new Thickness(0, 2, 0, 8)
                    });

                    // Progress bar
                    double safePct = Math.Min(1.0, Math.Max(0.0, pct));
                    var barBg = new Border
                    {
                        Height = 8, CornerRadius = new CornerRadius(4),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F0F0F0"))
                    };
                    var barFill = new Border
                    {
                        Height = 8, CornerRadius = new CornerRadius(4),
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        Background = new LinearGradientBrush(
                            (Color)ColorConverter.ConvertFromString(colorHex),
                            (Color)ColorConverter.ConvertFromString("#F8B739"),
                            new Point(0, 0), new Point(1, 0))
                    };
                    var barGrid = new Grid();
                    barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(safePct, GridUnitType.Star) });
                    barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0 - safePct, GridUnitType.Star) });
                    
                    Grid.SetColumnSpan(barBg, 2);
                    Grid.SetColumn(barFill, 0);
                    
                    barGrid.Children.Add(barBg);
                    barGrid.Children.Add(barFill);
                    midPanel.Children.Add(barGrid);

                    // Detailed breakdown (Games vs Tasks)
                    var breakdownPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
                    breakdownPanel.Children.Add(new TextBlock
                    {
                        Text = $"🎮 Juegos: {juegosCompletados}/{juegosTotal}", FontSize = 11, FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555")),
                        Margin = new Thickness(0, 0, 14, 0)
                    });
                    breakdownPanel.Children.Add(new TextBlock
                    {
                        Text = $"📝 Tareas: {tareasCompletados}/{tareasTotal}", FontSize = 11, FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555")),
                        Margin = new Thickness(0, 0, 14, 0)
                    });
                    midPanel.Children.Add(breakdownPanel);

                    Grid.SetColumn(midPanel, 1);
                    mainGrid.Children.Add(midPanel);

                    // Right section: XP badge
                    var xpPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
                    var xpBadge = new Border
                    {
                        CornerRadius = new CornerRadius(12),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)) { Opacity = 0.12 },
                        Padding = new Thickness(12, 6, 12, 6)
                    };
                    xpBadge.Child = new TextBlock
                    {
                        Text = $"{xp} XP", FontSize = 13, FontWeight = FontWeights.Bold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex)),
                        HorizontalAlignment = HorizontalAlignment.Center
                    };
                    xpPanel.Children.Add(xpBadge);
                    xpPanel.Children.Add(new TextBlock
                    {
                        Text = $"{(int)(pct * 100)}% completado", FontSize = 10, FontWeight = FontWeights.SemiBold,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#777")),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Margin = new Thickness(0, 4, 0, 0)
                    });

                    Grid.SetColumn(xpPanel, 2);
                    mainGrid.Children.Add(xpPanel);

                    // Action section: Stack buttons (Diploma + Reforzar)
                    var actionPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };

                    if (pct >= 1.0)
                    {
                        var btnDiploma = new Button
                        {
                            Content = "🏆 Ver Diploma",
                            FontWeight = FontWeights.Bold,
                            FontSize = 11,
                            Foreground = Brushes.White,
                            Cursor = Cursors.Hand,
                            Height = 28,
                            Width = 115,
                            Margin = new Thickness(0, 0, 0, 6),
                            ToolTip = "¡Felicidades! Abre tu Diploma de Maestría oficial de esta materia."
                        };
                        var dipBg = new LinearGradientBrush(
                            (Color)ColorConverter.ConvertFromString("#F1C40F"),
                            (Color)ColorConverter.ConvertFromString("#F39C12"),
                            new Point(0, 0), new Point(1, 1));
                        btnDiploma.Background = dipBg;

                        var dipBorderFactory = new FrameworkElementFactory(typeof(Border));
                        dipBorderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
                        dipBorderFactory.SetValue(Border.BackgroundProperty, dipBg);
                        dipBorderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0));

                        var dipContentPresenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
                        dipContentPresenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                        dipContentPresenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                        dipBorderFactory.AppendChild(dipContentPresenterFactory);

                        btnDiploma.Template = new ControlTemplate(typeof(Button))
                        {
                            VisualTree = dipBorderFactory
                        };

                        var currentAreaName = area;
                        var currentAreaIcon = icono;
                        btnDiploma.Click += (s, ev) =>
                        {
                            ev.Handled = true;
                            try
                            {
                                var dipWin = new LuminaDiplomaWindow(currentAreaName, currentAreaIcon, _usuario.Nombre);
                                dipWin.Owner = this;
                                dipWin.ShowDialog();
                            }
                            catch (Exception ex)
                            {
                                LuminaDialog.Error($"Error al mostrar diploma: {ex.Message}");
                            }
                        };
                        actionPanel.Children.Add(btnDiploma);
                    }

                    var btnReforzar = new Button
                    {
                        Content = "¡Reforzar! ⚡",
                        FontWeight = FontWeights.Bold,
                        FontSize = 12,
                        Foreground = Brushes.White,
                        Cursor = Cursors.Hand,
                        Height = 28,
                        Width = 115,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        ToolTip = "Refuerza tus temas más débiles en esta materia usando el sistema inteligente BKT."
                    };

                    var btnBg = new LinearGradientBrush(
                        (Color)ColorConverter.ConvertFromString(colorHex),
                        (Color)ColorConverter.ConvertFromString("#FF8D5C"),
                        new Point(0, 0), new Point(1, 1));
                    btnReforzar.Background = btnBg;

                    var borderFactory = new FrameworkElementFactory(typeof(Border));
                    borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
                    borderFactory.SetValue(Border.BackgroundProperty, btnBg);
                    borderFactory.SetValue(Border.BorderThicknessProperty, new Thickness(0));

                    var contentPresenterFactory = new FrameworkElementFactory(typeof(ContentPresenter));
                    contentPresenterFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
                    contentPresenterFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
                    borderFactory.AppendChild(contentPresenterFactory);

                    btnReforzar.Template = new ControlTemplate(typeof(Button))
                    {
                        VisualTree = borderFactory
                    };

                    var currentArea = area;
                    var areaObj = _areas.FirstOrDefault(a => a.Nombre == area);
                    double currentPct = pct;

                    btnReforzar.Click += async (s, ev) =>
                    {
                        ev.Handled = true;
                        try
                        {
                            var actDebil = await DatabaseHelper.GetActividadDebilPorAreaAsync(_usuario.Id, currentArea);
                            if (actDebil != null)
                            {
                                if (!EsActividadDesbloqueada(actDebil))
                                {
                                    LuminaDialog.Info("🔒 Esta actividad está bloqueada para tu plan actual. ¡Mejora a Premium para desbloquearla!", "Actividad Bloqueada");
                                    return;
                                }
                                var w = new ActivityWindow(actDebil, _usuario);
                                if (w.ShowDialog() == true)
                                {
                                    await DatabaseHelper.FixRachaAsync(_usuario.Id);
                                    await RefreshDatosPerfilAsync();
                                    MostrarVistaMaterias();
                                }
                            }
                            else
                            {
                                if (currentPct < 1.0)
                                {
                                    if (areaObj != null)
                                    {
                                        FiltrarPorMateria(areaObj);
                                    }
                                    else
                                    {
                                        LuminaDialog.Info("No pudimos encontrar actividades pendientes para esta materia.", "Materia en progreso");
                                    }
                                }
                                else
                                {
                                    LuminaDialog.Info("¡Increíble! Ya has completado todas las actividades disponibles en esta materia. 🏆", "Materia Dominada");
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            LuminaDialog.Error($"Error al iniciar refuerzo: {ex.Message}");
                        }
                    };

                    actionPanel.Children.Add(btnReforzar);

                    Grid.SetColumn(actionPanel, 3);
                    mainGrid.Children.Add(actionPanel);

                    card.Child = mainGrid;

                    // Click to filter on the main view
                    card.Cursor = Cursors.Hand;
                    if (areaObj != null)
                    {
                        card.MouseLeftButtonUp += (s, ev) => FiltrarPorMateria(areaObj);
                    }

                    PanelMateriasCards.Children.Add(card);
                }

                // Tip adaptativo según condición
                if (_usuario.Condicion != null)
                {
                    string tip = _usuario.Condicion switch
                    {
                        var c when c.Contains("TDAH", StringComparison.OrdinalIgnoreCase) => 
                            "💡 Tip: Intenta hacer sesiones cortas de 10-15 minutos con descansos entre materias.",
                        var c when c.Contains("Dislexia", StringComparison.OrdinalIgnoreCase) =>
                            "💡 Tip: Tómate tu tiempo con las lecturas. Leer en voz alta puede ayudar.",
                        var c when c.Contains("Autismo", StringComparison.OrdinalIgnoreCase) =>
                            "💡 Tip: Empieza por la materia que más te guste. La rutina te ayudará a sentirte cómodo.",
                        var c when c.Contains("Down", StringComparison.OrdinalIgnoreCase) =>
                            "💡 Tip: Practica con las actividades más fáciles primero. ¡Cada paso cuenta!",
                        _ => "💡 Tip: Completa al menos una actividad de cada materia para mantener un buen equilibrio."
                    };

                    var tipBorder = new Border
                    {
                        CornerRadius = new CornerRadius(12),
                        Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFF8E1")),
                        Padding = new Thickness(16, 12, 16, 12),
                        Margin = new Thickness(0, 8, 0, 0)
                    };
                    tipBorder.Child = new TextBlock
                    {
                        Text = tip, FontSize = 12, TextWrapping = TextWrapping.Wrap,
                        Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#7B6B2E"))
                    };
                    PanelMateriasCards.Children.Add(tipBorder);
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar materias: {ex.Message}");
            }
        }

        private void FiltrarPorMateria(AreaAprendizaje area)
        {
            OcultarTodosLosPaneles();
            if (PanelInicio == null) return;
            PanelInicio.Visibility = Visibility.Visible;
            if (PanelMisiones != null) PanelMisiones.Visibility = Visibility.Collapsed;
            TxtHeaderIcon.Text = area.Icono;
            TxtHeaderTitle.Text = area.Nombre;

            bool puedeJugar = !_usuario.RequierePago;
            var filtradasJuegos = _todasActividades
                .Where(a => a.Area.Equals(area.Nombre, StringComparison.OrdinalIgnoreCase) && TiposJuego.Contains(a.Tipo))
                .Select(a => new JuegoViewModel(a, puedeJugar)).ToList();
            var filtradasTareas = _todasActividades
                .Where(a => a.Area.Equals(area.Nombre, StringComparison.OrdinalIgnoreCase) && TiposTarea.Contains(a.Tipo))
                .Select(a => new JuegoViewModel(a, puedeJugar)).ToList();

            PanelHeaderJuegos.Visibility = filtradasJuegos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ListaJuegos.Visibility = filtradasJuegos.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            PanelHeaderTareas.Visibility = filtradasTareas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            ListaTareas.Visibility = filtradasTareas.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                
            ListaJuegos.ItemsSource = filtradasJuegos;
            ListaTareas.ItemsSource = filtradasTareas;
            TxtSubtitulo.Text = $"{area.Nombre} - {filtradasJuegos.Count + filtradasTareas.Count} actividades";
        }

        private async void MostrarVistaLogros()
        {
            _vistaActual = "Logros";
            OcultarTodosLosPaneles();
            PanelLogros.Visibility = Visibility.Visible;
            TxtHeaderIcon.Text = "🏆";
            TxtHeaderTitle.Text = "Mis Logros";
            TxtSubtitulo.Text = "¡Desbloquea logros completando actividades!";

            try
            {
                var obtenidos = await DatabaseHelper.GetLogrosEstudianteAsync(_usuario.Id);
                var todos = await DatabaseHelper.GetTodosLogrosAsync();
                var pendientes = todos.Where(t => !obtenidos.Any(o => o.Id == t.Id)).ToList();

                PanelLogrosObtenidos.Children.Clear();
                PanelLogrosPendientes.Children.Clear();

                if (obtenidos.Count == 0)
                {
                    TxtSinLogros.Visibility = Visibility.Visible;
                }
                else
                {
                    TxtSinLogros.Visibility = Visibility.Collapsed;
                    foreach (var logro in obtenidos)
                    {
                        PanelLogrosObtenidos.Children.Add(CrearLogroCard(logro, true));
                    }
                }

                foreach (var logro in pendientes)
                {
                    PanelLogrosPendientes.Children.Add(CrearLogroCard(logro, false));
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar logros: {ex.Message}");
            }
        }

        private Border CrearLogroCard(Logro logro, bool obtenido)
        {
            var bg = obtenido ? "#FFF9EC" : "#F5F5F5";
            var fgColor = obtenido ? "#2d2d2d" : "#AAA";
            var iconoOpacity = obtenido ? 1.0 : 0.4;

            var card = new Border
            {
                Width = 160, Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bg)),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Margin = new Thickness(0, 0, 12, 12)
            };
            card.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Colors.Black, Opacity = 0.04, BlurRadius = 10, ShadowDepth = 2
            };

            string displayIcon = (logro.EsSecreto && !obtenido) ? "❓" : IconHelper.GetLogroIcon(logro.Nombre);
            string displayNombre = (logro.EsSecreto && !obtenido) ? "Logro Secreto" : logro.Nombre;
            string displayDesc = (logro.EsSecreto && !obtenido) ? "Sigue jugando para descubrirlo..." : (obtenido ? $"⭐ +{logro.PuntosReward} pts" : logro.Descripcion ?? "");

            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            sp.Children.Add(new TextBlock
            {
                Text = displayIcon, FontSize = 32,
                HorizontalAlignment = HorizontalAlignment.Center, Opacity = iconoOpacity
            });
            sp.Children.Add(new TextBlock
            {
                Text = displayNombre, FontSize = 12, FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(fgColor)),
                HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 6, 0, 2)
            });
            sp.Children.Add(new TextBlock
            {
                Text = displayDesc,
                FontSize = 10, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(obtenido ? "#F8B739" : "#BBB")),
                HorizontalAlignment = HorizontalAlignment.Center, TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center
            });
            card.Child = sp;
            return card;
        }

        private async void MostrarVistaReportes()
        {
            _vistaActual = "Reportes";
            OcultarTodosLosPaneles();
            PanelReportes.Visibility = Visibility.Visible;
            TxtHeaderIcon.Text = "📊";
            TxtHeaderTitle.Text = "Mis Reportes";
            TxtSubtitulo.Text = "Tu progreso detallado por área y actividad";

            try
            {
                // XP por Area
                var xpAreas = await DatabaseHelper.GetXpPorAreaAsync(_usuario.Id);
                int maxXp = xpAreas.Count > 0 ? xpAreas.Max(x => x.Experiencia) : 1;
                var xpViewModels = xpAreas.Select(x => new XpAreaViewModel
                {
                    Icono = x.Icono, Area = x.Area, Xp = x.Experiencia,
                    BarWidth = Math.Max(10, (x.Experiencia / (double)maxXp) * 200),
                    BarColor = new SolidColorBrush((Color)ColorConverter.ConvertFromString(IconHelper.GetAreaColor(x.Area)))
                }).ToList();
                ListaXpAreas.ItemsSource = xpViewModels;

                // Historial reciente
                var historial = await DatabaseHelper.GetHistorialRecienteAsync(_usuario.Id, 10);
                if (historial.Count == 0)
                {
                    TxtSinHistorial.Visibility = Visibility.Visible;
                    ListaHistorial.ItemsSource = null;
                }
                else
                {
                    TxtSinHistorial.Visibility = Visibility.Collapsed;
                    ListaHistorial.ItemsSource = historial.Select(h => new HistorialViewModel
                    {
                        Nombre = h.Nombre,
                        Icono = IconHelper.GetActividadIcon(h.Nombre),
                        FechaStr = h.FechaRealizada.ToString("dd/MM/yyyy HH:mm"),
                        PuntosStr = $"⭐ +{h.PuntosGanados} pts",
                        PuntajeStr = h.Puntaje.HasValue ? $"{h.Puntaje}% correcto" : ""
                    }).ToList();
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar reportes: {ex.Message}");
            }
        }

        // ===== EVENT HANDLERS =====
        private async void BtnMenuInicio_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) await MostrarVistaInicio(); }
        private void BtnMenuMisMaterias_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaMaterias(); }
        private void BtnMenuTareas_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaTareas(); }
        private void BtnMenuJuegos_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaJuegos(); }
        private void BtnMenuLogros_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaLogros(); }
        private void BtnMenuReportes_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaReportes(); }
        private void BtnMenuZonaCalma_Checked(object sender, RoutedEventArgs e) { if (IsLoaded) MostrarVistaZonaCalma(); }

        private void MostrarVistaZonaCalma()
        {
            _vistaActual = "ZonaCalma";
            OcultarTodosLosPaneles();
            if (PanelZonaCalma == null) return;
            PanelZonaCalma.Visibility = Visibility.Visible;
            TxtHeaderIcon.Text = "🧘";
            TxtHeaderTitle.Text = "Zona de Calma";
            TxtSubtitulo.Text = "Tómate un descanso, respira y relájate.";
        }

        private void BtnMenuMiPlan_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            _vistaActual = "MiPlan";
            OcultarTodosLosPaneles();
            if (PanelMiPlan == null) return;
            PanelMiPlan.Visibility = Visibility.Visible;
            TxtHeaderIcon.Text = "💎";
            TxtHeaderTitle.Text = "Mi Plan";
            TxtSubtitulo.Text = "Administra tu suscripción y beneficios.";

            string planActual = _usuario.Plan ?? "Plan Basico (Gratis)";
            TxtPlanActual.Text = planActual;

            if (_usuario.RequierePago)
                TxtPlanEstado.Text = "⚠️ Tu plan tiene un pago pendiente. Contacta a tu administrador.";
            else if (planActual.Contains("Premium") && _usuario.Pagado)
                TxtPlanEstado.Text = "✅ Plan activo · Disfrutas de +50% XP en todas las actividades.";
            else if (planActual.Contains("Becado"))
                TxtPlanEstado.Text = "🎓 Becado · Tienes acceso completo sin costo.";
            else
                TxtPlanEstado.Text = "";

            // Reset all cards
            var cards = new[] { (CardPlanBasico, BtnPlanBasico, "Basico"), (CardPlanEstandar, BtnPlanEstandar, "Estandar"), (CardPlanPremium, BtnPlanPremium, "Premium"), (CardPlanBecado, BtnPlanBecado, "Becado") };
            foreach (var (card, btn, key) in cards)
            {
                bool esMio = planActual.Contains(key, StringComparison.OrdinalIgnoreCase);
                if (esMio)
                {
                    card.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
                    card.BorderThickness = new Thickness(3);
                    btn.Content = "✅ Plan Actual";
                    btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
                    btn.IsEnabled = false;
                }
                else
                {
                    btn.IsEnabled = true;
                }
            }

            // Actualizar panel de Gestión de Pagos
            if (SeccionGestionarPago != null && TxtEstadoPagoGestion != null && BtnGestionarPago != null)
            {
                if (_usuario.RequierePago)
                {
                    TxtEstadoPagoGestion.Text = $"⚠️ Tienes un pago pendiente para tu {planActual}. Presiona Pagar para activar tu cuenta.";
                    BtnGestionarPago.Content = "💳 Pagar Ahora";
                    BtnGestionarPago.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C")); // Rojo atención
                }
                else if (planActual.Contains("Premium") || planActual.Contains("Estandar"))
                {
                    TxtEstadoPagoGestion.Text = $"✅ ¡Tu {planActual} está al día! Disfrutas de todos los beneficios premium.";
                    BtnGestionarPago.Content = "💳 Ver Opciones";
                    BtnGestionarPago.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60")); // Verde activo
                }
                else
                {
                    TxtEstadoPagoGestion.Text = "ℹ️ Tu plan actual no requiere pagos de suscripción. ¡Cámbiate a Premium para acceder a minijuegos!";
                    BtnGestionarPago.Content = "💳 Opciones de Pago";
                    BtnGestionarPago.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8B739")); // Oro
                }
            }
        }

        private void BtnGestionarPago_Click(object sender, RoutedEventArgs e)
        {
            var win = new GestionarPagoDialog(_usuario);
            win.Owner = this;
            if (win.ShowDialog() == true)
            {
                // Refrescar el estado del panel
                BtnMenuMiPlan_Checked(null!, null!);

                // Ocultar el banner de pago pendiente si el pago fue exitoso
                BannerPago.Visibility = _usuario.RequierePago ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async void BtnSolicitarPlan_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string planSolicitado)
            {
                if (_usuario.Plan == planSolicitado)
                {
                    LuminaDialog.Info("Ya tienes este plan activo.", "Info");
                    return;
                }
                if (LuminaDialog.Confirm($"¿Deseas solicitar el cambio al plan '{planSolicitado}'?\n\nTu administrador recibirá la solicitud y actualizará tu cuenta.", "Solicitar Cambio de Plan"))
                {
                    try
                    {
                        // Anti-spam: bloquear si ya hay una solicitud al mismo plan en las últimas 24h.
                        // Antes el niño podía hacer 100 clicks y reventar la campana del admin.
                        bool yaSolicitado = await DatabaseHelper.YaExisteSolicitudPlanRecienteAsync(_usuario.Id, planSolicitado);
                        if (yaSolicitado)
                        {
                            LuminaDialog.Info("Ya enviaste una solicitud para este plan recientemente.\nEspera a que tu administrador la revise.", "Solicitud Pendiente");
                            return;
                        }

                        // Registrar solicitud como observación al admin
                        await DatabaseHelper.AgregarObservacionAsync(
                            _usuario.Id, _usuario.Id,
                            $"El estudiante {_usuario.NombreCompleto} solicita cambio al plan: {planSolicitado}",
                            "Solicitud de Plan");
                        LuminaDialog.Success("✅ ¡Solicitud enviada!\n\nTu administrador revisará tu petición pronto.", "Solicitud Enviada");
                    }
                    catch (Exception ex)
                    {
                        LuminaDialog.Error($"Error al enviar solicitud: {ex.Message}");
                    }
                }
            }
        }

        private void BtnReproducirMusica_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string tag) return;

            // Siempre paramos lo que estuviera sonando antes de actuar
            try { _mediaPlayer.Stop(); } catch { }
            BtnDetenerMusica.Visibility = Visibility.Collapsed;

            // El botón "Detener" simplemente para — no toca nada nuevo.
            if (tag == "Detener" || tag == "Stop") return;

            // Mapeo de tag → nombre de archivo + URL de fallback online.
            // Si tenés archivos locales en Assets/Audio (incluidos en el csproj
            // con CopyToOutputDirectory), se usan SIEMPRE primero.
            (string fileName, string fallbackUrl) source = tag switch
            {
                "Piano"  => ("piano.mp3",  "https://ia800901.us.archive.org/33/items/calm-piano-music/Calm%20Piano%20Music.mp3"),
                "Lluvia" => ("lluvia.mp3", "https://ia800508.us.archive.org/8/items/RainSounds10HoursTheSoundOfRainMeditationAutogeni/Rain%20Sounds%2010%20Hours%20The%20Sound%20of%20Rain%20Meditation%20Autogeni.mp3"),
                "Olas"   => ("olas.mp3",   "https://ia801905.us.archive.org/16/items/OceanWaves_201611/Ocean%20Waves.mp3"),
                _        => ("", "")
            };

            if (string.IsNullOrEmpty(source.fileName)) return;

            try
            {
                // Buscar archivo local en Assets/Audio (relativo al ejecutable)
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string localPath = System.IO.Path.Combine(baseDir, "Assets", "Audio", source.fileName);

                Uri uri;
                if (System.IO.File.Exists(localPath))
                {
                    uri = new Uri(localPath, UriKind.Absolute);
                }
                else if (!string.IsNullOrEmpty(source.fallbackUrl))
                {
                    uri = new Uri(source.fallbackUrl, UriKind.Absolute);
                }
                else
                {
                    LuminaDialog.Warning($"No se encontró el archivo de audio '{source.fileName}'.\nColocalo en Assets/Audio/", "Audio no disponible");
                    return;
                }

                _mediaPlayer.Open(uri);
                _mediaPlayer.Volume = SldVolumen != null ? SldVolumen.Value : 0.5;
                _mediaPlayer.Play();

                // Loop infinito: cuando termina el clip, lo reabrimos.
                _mediaPlayer.MediaEnded -= MediaPlayer_LoopOnEnded;
                _mediaPlayer.MediaEnded += MediaPlayer_LoopOnEnded;

                BtnDetenerMusica.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                LuminaDialog.Warning($"No se pudo reproducir la música.\nDetalle: {ex.Message}", "Error de Audio");
            }
        }

        // Handler que hace loop: cuando termina el media, reposiciona al principio y vuelve a reproducir.
        private void MediaPlayer_LoopOnEnded(object? sender, EventArgs e)
        {
            try
            {
                _mediaPlayer.Position = TimeSpan.Zero;
                _mediaPlayer.Play();
            }
            catch { }
        }

        private void SldVolumen_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_mediaPlayer != null)
            {
                _mediaPlayer.Volume = e.NewValue;
            }
        }

        private void UpdateXpBar(int starPoints, int xp)
        {
            if (_perfil == null) return;

            int nivel = _perfil.NivelMascota;

            // El texto de XP se muestra en TxtNivelGrado junto al plan y racha
            // La barra del sidebar la actualiza MostrarVistaInicio() con el progreso del camino diario.
            // Aquí solo actualizamos el nivel/racha y las estrellas.

            // Plan badge + racha
            string planBadge = "";
            if (_usuario.Plan == "Premium" && _usuario.Pagado) planBadge = "💎 ";
            else if (_usuario.Plan == "Becado") planBadge = "🎓 ";

            // Dynamic classroom based on mascot level and streak
            string aulaYEmoji = GetAulaYEmoji(nivel, _perfil.RachaDias);
            TxtNivelGrado.Text = $"{planBadge}Nivel {nivel} · {aulaYEmoji}";

            // Actualizar el badge de racha visualmente.
            ActualizarBadgeRacha(_perfil.RachaDias);

            // Actualizar estrellas (basadas en XP dentro del nivel actual)
            int xpNivelAnterior   = _perfil.XpNivelAnterior;
            int xpSiguienteNivel  = _perfil.XpParaSiguienteNivel;
            int xpEnNivel         = xp - xpNivelAnterior;
            int xpNecesario       = xpSiguienteNivel - xpNivelAnterior;
            double pctXp = xpNecesario > 0 ? (double)xpEnNivel / xpNecesario : 0;
            pctXp = Math.Clamp(pctXp, 0, 1);

            if (PanelEstrellas != null)
            {
                PanelEstrellas.Children.Clear();
                int estrellasLlenas = (int)(pctXp * 5);
                for (int i = 0; i < 5; i++)
                {
                    if (i < estrellasLlenas)
                        PanelEstrellas.Children.Add(new TextBlock { Text = "⭐", FontSize = 14, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8B739")) });
                    else
                        PanelEstrellas.Children.Add(new TextBlock { Text = "☆", FontSize = 14, Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9BA1D2")) });
                }
            }
        }

        private string GetAulaYEmoji(int nivel, int racha)
        {
            if (racha >= 14 || nivel >= 8)
                return "Aula Galaxia 🌌";
            if (racha >= 7 || nivel >= 5)
                return "Aula Selva 🌴";
            if (racha >= 3 || nivel >= 3)
                return "Aula Océano 🐬";
            return "Aula Arcoíris 🌈";
        }

        /// <summary>
        /// Pinta y anima el badge de racha del sidebar según los días seguidos del estudiante.
        ///   0 días        → oculto
        ///   1-2 días      → gris oscuro, sin pulso
        ///   3-6 días      → naranja con sombra suave
        ///   7+ días       → rojo intenso con pulso de opacidad (efecto fuego vivo)
        ///   14+ días      → emoji + sufijo "🔥🔥"
        ///   30+ días      → "🔥🔥🔥"
        /// </summary>
        private void ActualizarBadgeRacha(int dias)
        {
            if (BadgeRacha == null || TxtRachaDias == null || IconoRacha == null) return;

            if (dias <= 0)
            {
                BadgeRacha.Visibility = Visibility.Collapsed;
                BadgeRacha.BeginAnimation(UIElement.OpacityProperty, null); // detener cualquier animación previa
                return;
            }

            BadgeRacha.Visibility = Visibility.Visible;
            TxtRachaDias.Text = dias.ToString();

            // Color y emoji según intensidad
            Color border, shadow;
            string icono;
            bool pulse = false;

            if (dias >= 30) { icono = "🔥🔥🔥"; border = Color.FromRgb(0xFF, 0x2A, 0x2A); shadow = border; pulse = true; }
            else if (dias >= 14) { icono = "🔥🔥"; border = Color.FromRgb(0xFF, 0x4F, 0x2A); shadow = border; pulse = true; }
            else if (dias >= 7)  { icono = "🔥";   border = Color.FromRgb(0xFF, 0x6F, 0x3C); shadow = border; pulse = true; }
            else if (dias >= 3)  { icono = "🔥";   border = Color.FromRgb(0xFF, 0x9F, 0x42); shadow = border; }
            else                  { icono = "🔥";   border = Color.FromRgb(0x9C, 0x7A, 0x55); shadow = border; }

            IconoRacha.Text = icono;
            BadgeRacha.BorderBrush = new SolidColorBrush(border);
            BadgeRacha.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = shadow,
                Opacity = pulse ? 0.7 : 0.45,
                BlurRadius = pulse ? 18 : 12,
                ShadowDepth = 0
            };

            // Detener animación previa
            BadgeRacha.BeginAnimation(UIElement.OpacityProperty, null);

            // Pulso suave para rachas largas (un solo storyboard, 24fps — barato)
            if (pulse)
            {
                var anim = new System.Windows.Media.Animation.DoubleAnimation
                {
                    From = 0.85, To = 1.0,
                    Duration = new Duration(TimeSpan.FromSeconds(1.3)),
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
                };
                System.Windows.Media.Animation.Timeline.SetDesiredFrameRate(anim, 24);
                BadgeRacha.BeginAnimation(UIElement.OpacityProperty, anim);
            }
        }

        private void AdjustSidebarContrast(bool isLight)
        {
            try
            {
                if (isLight)
                {
                    // Cambiar a color oscuro para fondo claro
                    var darkBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#333333"));
                    var darkGrayBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555555"));

                    TxtNombreCompleto.Foreground = darkBrush;
                    TxtNivelGrado.Foreground = darkGrayBrush;
                    
                    LblMiProgreso.Foreground = darkGrayBrush;
                    TxtXp.Foreground = darkBrush;
                    
                    LblMenuEspacio.Foreground = darkGrayBrush;
                    LblMenuMaterias.Foreground = darkGrayBrush;
                    LblMenuProgreso.Foreground = darkGrayBrush;
                    LblMenuActividades.Foreground = darkGrayBrush;
                    LblMenuRecompensas.Foreground = darkGrayBrush;
                    if (FindName("LblMenuCuenta") is System.Windows.Controls.TextBlock lc) lc.Foreground = darkGrayBrush;
                    if (FindName("LblMenuBienestar") is System.Windows.Controls.TextBlock lb) lb.Foreground = darkGrayBrush;

                    // Cambiar el estilo de los RadioButtons a la versión clara
                    var lightStyle = (Style)FindResource("MenuButtonStyleLight");
                    if (lightStyle != null)
                    {
                        foreach (var child in PanelMenuLinks.Children)
                        {
                            if (child is RadioButton rb) rb.Style = lightStyle;
                        }
                    }

                    if (FindName("BtnLogout") is Button btnLogoutLight)
                    {
                        btnLogoutLight.Style = (Style)FindResource("StudentLogoutBtnLight");
                    }
                    
                    // Cambiar estrellas vacias a gris oscuro para que se vean
                    if (PanelEstrellas != null)
                    {
                        foreach(var child in PanelEstrellas.Children)
                        {
                            if (child is TextBlock tb && tb.Text == "☆") tb.Foreground = darkGrayBrush;
                        }
                    }
                }
                else
                {
                    // Cambiar a color claro para fondo oscuro
                    var lightBrush = new SolidColorBrush(Colors.White);
                    var lightGrayBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#9BA1D2"));

                    TxtNombreCompleto.Foreground = lightBrush;
                    TxtNivelGrado.Foreground = lightGrayBrush;
                    
                    LblMiProgreso.Foreground = lightGrayBrush;
                    TxtXp.Foreground = lightBrush;
                    
                    LblMenuEspacio.Foreground = lightGrayBrush;
                    LblMenuMaterias.Foreground = lightGrayBrush;
                    LblMenuProgreso.Foreground = lightGrayBrush;
                    LblMenuActividades.Foreground = lightGrayBrush;
                    LblMenuRecompensas.Foreground = lightGrayBrush;
                    if (FindName("LblMenuCuenta") is System.Windows.Controls.TextBlock lc2) lc2.Foreground = lightGrayBrush;
                    if (FindName("LblMenuBienestar") is System.Windows.Controls.TextBlock lb2) lb2.Foreground = lightGrayBrush;

                    var darkStyle = (Style)FindResource("MenuButtonStyle");
                    if (darkStyle != null)
                    {
                        foreach (var child in PanelMenuLinks.Children)
                        {
                            if (child is RadioButton rb) rb.Style = darkStyle;
                        }
                    }

                    if (FindName("BtnLogout") is Button btnLogoutDark)
                    {
                        btnLogoutDark.Style = (Style)FindResource("StudentLogoutBtn");
                    }
                    
                    if (PanelEstrellas != null)
                    {
                        foreach(var child in PanelEstrellas.Children)
                        {
                            if (child is TextBlock tb && tb.Text == "☆") tb.Foreground = lightGrayBrush;
                        }
                    }
                }
            }
            catch { }
        }

        /// <summary>
        /// Lightweight refresh: reloads profile data (XP, StarPoints, avatar, title)
        /// and updates the sidebar/header without resetting the current view.
        /// Llamado tras volver de Tienda / Pase / Ruleta para reflejar lo recién equipado.
        /// </summary>
        private async Task RefreshDatosPerfilAsync()
        {
            try
            {
                _perfil = await DatabaseHelper.GetPerfilEstudianteAsync(_usuario.Id);
                if (_perfil != null)
                {
                    // Avatar: prioridad al equipado de tienda, sino mascota.
                    if (!string.IsNullOrEmpty(_perfil.AvatarActual))
                        TxtAvatar.Text = IconHelper.GetAvatarActualEmoji(_perfil.AvatarActual);
                    else
                        TxtAvatar.Text = IconHelper.GetMascotaAvatar(_perfil.TipoMascota, _perfil.NivelMascota);

                    // Título: si no hay, limpiar (evita mostrar uno viejo después de desequipar).
                    TxtTituloActivo.Text = !string.IsNullOrEmpty(_perfil.TituloActual)
                        ? $"✨ {_perfil.TituloActual}"
                        : "";

                    _ = DatabaseHelper.SaveNivelMascotaAsync(_perfil.IdUsuario, _perfil.NivelMascota, _perfil.TipoMascota);
                    UpdateXpBar(_perfil.StarPoints, _perfil.ExperienciaXp);
                }
            }
            catch { }
        }

        /// <summary>
        /// Restores the view that was active before a dialog was opened.
        /// </summary>
        private async void RestaurarVista(string vista)
        {
            switch (vista)
            {
                case "Juegos":    BtnMenuJuegos.IsChecked = true; break;
                case "Tareas":    BtnMenuTareas.IsChecked = true; break;
                case "Materias":  BtnMenuMaterias.IsChecked = true; break;
                case "Logros":    BtnMenuLogros.IsChecked = true; break;
                case "Reportes":  BtnMenuReportes.IsChecked = true; break;
                case "ZonaCalma": BtnMenuZonaCalma.IsChecked = true; break;
                case "MiPlan":    BtnMenuMiPlan.IsChecked = true; break;
                default:          BtnMenuInicio.IsChecked = true; break;
            }
            await RefrescarVistaActualAsync();
        }

        private async Task RefrescarVistaActualAsync()
        {
            try
            {
                switch (_vistaActual)
                {
                    case "Inicio":    await MostrarVistaInicio(); break;
                    case "Juegos":    MostrarVistaJuegos(); break;
                    case "Tareas":    MostrarVistaTareas(); break;
                    case "Materias":  MostrarVistaMaterias(); break;
                    case "Logros":    MostrarVistaLogros(); break;
                    case "Reportes":  MostrarVistaReportes(); break;
                    case "ZonaCalma": MostrarVistaZonaCalma(); break;
                    case "MiPlan":    BtnMenuMiPlan_Checked(null!, null!); break;
                    default:          await MostrarVistaInicio(); break;
                }
            }
            catch { }
        }

        private async Task CargarRankingAsync()
        {
            try
            {
                var topDb = await DatabaseHelper.GetTopEstudiantesAsync(5);
                var ranking = new List<RankingViewModel>();
                string[] medallas = { "🥇", "🥈", "🥉", "4", "5" };
                
                int maxPuntos = topDb.Count > 0 ? topDb[0].puntos : 1;
                if (maxPuntos == 0) maxPuntos = 1;

                for (int i = 0; i < topDb.Count; i++)
                {
                    bool esYo = topDb[i].nombre.Equals(_usuario.NombreCompleto.Trim(), StringComparison.OrdinalIgnoreCase);
                    string nombreMostrar = esYo ? $"{topDb[i].nombre} (tú)" : topDb[i].nombre;
                    string colorBar = esYo ? "#FF9F7A" : (i == 0 ? "#F4D03F" : "#554DE0");
                    
                    ranking.Add(new RankingViewModel
                    {
                        Posicion = i < medallas.Length ? medallas[i] : (i + 1).ToString(),
                        Avatar = topDb[i].avatar,
                        Nombre = nombreMostrar,
                        Puntos = topDb[i].puntos,
                        EsUsuario = esYo,
                        ColorBarra = colorBar,
                        BarWidth = (topDb[i].puntos / (double)maxPuntos) * 100
                    });
                }
                
                ListaRanking.ItemsSource = ranking;
            }
            catch { }
        }

        private async void BtnJugar_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (sender is Button btn)
                {
                    JuegoViewModel? jvm = null;
                    if (btn.DataContext is JuegoViewModel directJvm)
                    {
                        jvm = directJvm;
                    }
                    else if (btn.DataContext is NodoRutaViewModel nodo)
                    {
                        jvm = nodo.JuegoVM;
                    }

                    if (jvm != null)
                    {
                        if (!jvm.PuedeJugar)
                        {
                            LuminaDialog.Info("🔒 Tu plan está pendiente de activación.\nContacta al administrador para desbloquear los juegos.", "Plan Pendiente");
                            return;
                        }

                        int jugadasHoy = await DatabaseHelper.ContarActividadJugadaHoyAsync(_usuario.Id, jvm.Actividad.Id);
                        bool esPremiumOBecado = _usuario.Plan != null && (_usuario.Plan.Contains("Premium") || _usuario.Plan.Contains("Becado"));
                        if (!esPremiumOBecado && jugadasHoy >= 2)
                        {
                            LuminaDialog.Info($"Ya has jugado '{jvm.Actividad.Nombre}' el máximo de veces permitidas por hoy (2 veces).\n¡Intenta otra actividad!\n\n(Los planes Premium y Becado tienen intentos ilimitados).", "Límite Diario Alcanzado");
                            return;
                        }

                        var vistaAntes = _vistaActual;
                        var w = new ActivityWindow(jvm.Actividad, _usuario);
                        if (w.ShowDialog() == true)
                        {
                            // Fix racha after completing activity
                            await DatabaseHelper.FixRachaAsync(_usuario.Id);
                            await RefreshDatosPerfilAsync();
                            RestaurarVista(vistaAntes);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al abrir la actividad: {ex.Message}");
            }
        }

        private void BtnPerfil_Click(object sender, MouseButtonEventArgs e)
        {
            var vistaAntes = _vistaActual;
            var w = new PerfilEstudianteWindow(_usuario);
            w.Owner = this;
            w.ShowDialog();
            _ = RefreshDatosPerfilAsync();
            RestaurarVista(vistaAntes);
        }

        private async void BtnTienda_SidebarClick(object sender, RoutedEventArgs e)
        {
            var vistaAntes = _vistaActual;
            var w = new TiendaWindow(_usuario);
            w.Owner = this;
            w.ShowDialog();
            await RefreshDatosPerfilAsync();
            RestaurarVista(vistaAntes);
        }

        private async void BtnPaseLumina_SidebarClick(object sender, RoutedEventArgs e)
        {
            if (_perfil != null)
            {
                var vistaAntes = _vistaActual;
                var w = new PaseLuminaWindow(_perfil);
                w.Owner = this;
                w.ShowDialog();
                await RefreshDatosPerfilAsync();
                RestaurarVista(vistaAntes);
            }
            else
            {
                LuminaDialog.Info("Cargando perfil... por favor intenta de nuevo en unos segundos.");
            }
        }



        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            if (LuminaDialog.Confirm("¿Estás seguro que quieres cerrar sesión?", "Cerrar Sesión"))
            {
                new LoginWindow().Show();
                Close();
            }
        }


        private async void BtnPremiumGame_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var vistaAntes = _vistaActual;
                // Nueva ventana con selector + juegos HTML premium
                var premiumWindow = new PremiumHtmlGameWindow();
                if (premiumWindow.ShowDialog() == true)
                {
                    int xp = premiumWindow.PuntajeFinal;
                    int sp = premiumWindow.EstrellasGanadas;
                    if (xp > 0 || sp > 0)
                    {
                        // Actualizar XP y SP directamente sin llamar al SP (evita FK con id=0)
                        await using var conn = LuminaKids.Data.DatabaseHelper.GetConnection();
                        await conn.OpenAsync();
                        var cmd = new Microsoft.Data.SqlClient.SqlCommand(
                            @"UPDATE PerfilEstudiante 
                              SET experiencia_xp       = ISNULL(experiencia_xp, 0) + @xp,
                                  star_points          = ISNULL(star_points, 0)    + @sp,
                                  puntos_historicos    = ISNULL(puntos_historicos,0) + @sp,
                                  ultima_actividad     = GETDATE()
                              WHERE id_usuario = @id", conn);
                        cmd.Parameters.AddWithValue("@xp", xp);
                        cmd.Parameters.AddWithValue("@sp", sp);
                        cmd.Parameters.AddWithValue("@id", _usuario.Id);
                        await cmd.ExecuteNonQueryAsync();

                        LuminaDialog.Success(
                            "¡Felicidades Pionero!\n\nHas ganado " + xp + " XP y " + sp + " Star Points en tu aventura premium. 🌟",
                            "Recompensa Premium");

                        await RefreshDatosPerfilAsync();
                    }
                }
                RestaurarVista(vistaAntes);
            }
            catch (Exception ex)
            {
                LuminaDialog.Error("Error al guardar recompensa del juego: " + ex.Message);
            }
        }
        private void ApplyCurrentTheme()
        {
            var t = ThemeManager.Current;
            SidebarBorder.Background = t.SidebarBrush;
            if (FindName("FondoAnimado") is StarFieldCanvas sf)
            {
                sf.BackgroundBrush = t.BackgroundBrush;
                sf.StarColor = t.StarColor;
            }
            AdjustSidebarContrastFromTheme(t);
        }

        private void AdjustSidebarContrastFromTheme(LuminaTheme t)
        {
            AdjustSidebarContrast(t.SidebarIsLight);

            // Texto del CONTENIDO principal — usa ContentIsLight (independiente del sidebar)
            bool cl = t.ContentIsLight;
            Resources["MainTextBrush"]      = cl ? new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x11)) : new SolidColorBrush(Colors.White);
            Resources["MainTextMutedBrush"] = cl ? new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)) : new SolidColorBrush(Color.FromRgb(0xC8, 0xCD, 0xE8));
            Resources["MenuIconBgBrush"]    = t.SidebarIsLight ? new SolidColorBrush(Color.FromRgb(0xF0, 0xF2, 0xF5)) : new SolidColorBrush(Color.FromRgb(0x33, 0x2E, 0x66));

            // Dynamic resources for student dashboard panels and glassmorphism cards
            Resources["StudentCardBgBrush"] = cl 
                ? new SolidColorBrush(Colors.White) 
                : new SolidColorBrush(Color.FromArgb(0x15, 0xFF, 0xFF, 0xFF));
            Resources["StudentCardBorderBrush"] = cl 
                ? new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)) 
                : new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));
            Resources["StudentInnerCardBgBrush"] = cl 
                ? new SolidColorBrush(Color.FromRgb(0xF8, 0xFA, 0xFC)) 
                : new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
            Resources["StudentInnerCardBorderBrush"] = cl 
                ? new SolidColorBrush(Color.FromRgb(0xE2, 0xE8, 0xF0)) 
                : new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));

            Resources["StudentActivityCardBgBrush"] = cl 
                ? new SolidColorBrush(Colors.White) 
                : new SolidColorBrush(Color.FromRgb(0x1E, 0x1B, 0x35)); // Deep elegant dark card background

            Resources["StudentPopupBgBrush"] = cl 
                ? new SolidColorBrush(Colors.White) 
                : new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x2C));
            Resources["StudentPopupTextBrush"] = cl 
                ? new SolidColorBrush(Color.FromRgb(0x2C, 0x3E, 0x50)) 
                : new SolidColorBrush(Colors.White);

            // Dynamic resources for Plan Cards
            Resources["PlanCardBasicoBg"] = cl ? new SolidColorBrush(Color.FromRgb(0xF1, 0xF5, 0xF9)) : new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF));
            Resources["PlanCardBorderBasico"] = cl ? new SolidColorBrush(Color.FromRgb(0xCB, 0xD5, 0xE1)) : new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF));

            Resources["PlanCardEstandarBg"] = cl ? new SolidColorBrush(Color.FromRgb(0xE0, 0xF2, 0xFE)) : new SolidColorBrush(Color.FromArgb(0x33, 0x85, 0xC1, 0xE9));
            Resources["PlanCardBorderEstandar"] = cl ? new SolidColorBrush(Color.FromRgb(0x7D, 0xD3, 0xFC)) : new SolidColorBrush(Color.FromRgb(0x85, 0xC1, 0xE9));

            Resources["PlanCardPremiumBg"] = cl ? new SolidColorBrush(Color.FromRgb(0xFE, 0xF3, 0xC7)) : new SolidColorBrush(Color.FromArgb(0x33, 0xF8, 0xB7, 0x39));
            Resources["PlanCardBorderPremium"] = cl ? new SolidColorBrush(Color.FromRgb(0xFC, 0xD3, 0x4D)) : new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39));

            Resources["PlanCardBecadoBg"] = cl ? new SolidColorBrush(Color.FromRgb(0xDC, 0xFC, 0xE7)) : new SolidColorBrush(Color.FromArgb(0x33, 0x27, 0xAE, 0x60));
            Resources["PlanCardBorderBecado"] = cl ? new SolidColorBrush(Color.FromRgb(0x86, 0xEF, 0xAC)) : new SolidColorBrush(Color.FromRgb(0x27, 0xAE, 0x60));

            Resources["PlanCardTextMain"] = cl ? new SolidColorBrush(Color.FromRgb(0x1E, 0x29, 0x3B)) : new SolidColorBrush(Colors.White);
            Resources["PlanCardTextMuted"] = cl ? new SolidColorBrush(Color.FromRgb(0x64, 0x74, 0x8B)) : new SolidColorBrush(Color.FromRgb(0xC8, 0xCD, 0xE8));
        }
    }
    // ===== VIEW MODELS =====
    public class JuegoViewModel
    {
        public Actividad Actividad { get; }
        public bool PuedeJugar { get; }
        public string Nombre => Actividad.Nombre;
        public string AreaNivel => $"{Actividad.Area} - {Actividad.Nivel}";
        public string IconoRender => IconHelper.GetActividadIcon(Actividad.Nombre);
        public Brush BgColor => new SolidColorBrush((Color)ColorConverter.ConvertFromString(IconHelper.GetAreaColor(Actividad.Area))) { Opacity = 0.15 };
        public string TiempoStr => $"{(Actividad.TiempoSegundos ?? 60) / 60} min";
        public string PuntosStr => $"{Actividad.PuntosBase} pts";
        
        // Payment-related visual properties
        public Visibility LockVisibility => PuedeJugar ? Visibility.Collapsed : Visibility.Visible;
        public Brush BtnColor => new SolidColorBrush((Color)ColorConverter.ConvertFromString(PuedeJugar ? "#F8B739" : "#CCCCCC"));
        public string BtnIcon => PuedeJugar ? "▶" : "🔒";
        public string BtnText => PuedeJugar ? "Jugar" : "Bloqueado";
        public string JugarTooltip => PuedeJugar ? "¡Haz clic para jugar!" : "¡Mejora a Premium para jugar niveles superiores!";

        public JuegoViewModel(Actividad act, bool puedeJugar)
        {
            Actividad = act;
            PuedeJugar = puedeJugar;
        }
    }

    public class RankingViewModel
    {
        public string Posicion { get; set; } = "";
        public string Avatar { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int Puntos { get; set; }
        public string PuntosStr => $"{Puntos} pts";
        public bool EsUsuario { get; set; }
        public string ColorNombre => EsUsuario ? "#FF9F7A" : "#2d2d2d";
        public string ColorBarra { get; set; } = "#554DE0";
        public double BarWidth { get; set; } = 100;
    }

    public class XpAreaViewModel
    {
        public string Icono { get; set; } = "";
        public string Area { get; set; } = "";
        public int Xp { get; set; }
        public string XpStr => $"{Xp} XP";
        public double BarWidth { get; set; }
        public Brush BarColor { get; set; } = Brushes.Gold;
    }

    public class HistorialViewModel
    {
        public string Nombre { get; set; } = "";
        public string Icono { get; set; } = "";
        public string FechaStr { get; set; } = "";
        public string PuntosStr { get; set; } = "";
        public string PuntajeStr { get; set; } = "";
    }

    public class NodoRutaViewModel
    {
        public JuegoViewModel JuegoVM { get; set; } = null!;
        public int Indice { get; set; }
        public int ColumnaActividad { get; set; }
        public int ColumnaEtiqueta { get; set; }
        public bool EsActual { get; set; }
        public bool Completada { get; set; }
        public bool LineaCompletada { get; set; }
        public bool EsRefuerzo { get; set; }

        public string Nombre => JuegoVM.Nombre;
        public string RecompensaStr => Completada ? "✅ Completada" : (EsRefuerzo ? "🎯 Refuerzo" : $"+{JuegoVM.Actividad.PuntosBase} ⭐");

        public string BgColorStr => Completada ? "#E8F5E9" : (EsRefuerzo ? "#FFF0F0" : (EsActual ? "#FFF3E0" : "#FFFFFF"));
        public Color SombraColor => Completada ? Colors.Green : (EsActual ? (Color)ColorConverter.ConvertFromString("#F8B739") : Colors.Black);
        public double OpacidadSombra => Completada ? 0.2 : (EsActual ? 0.4 : 0.05);
        public string IconoRender => Completada ? "✅" : JuegoVM.IconoRender;
        public Visibility LockVisibility => Completada ? Visibility.Collapsed : JuegoVM.LockVisibility;

        /// <summary>Color rojito coral si la línea de progreso continuo está completada, gris si no.</summary>
        public Brush LineaBrush => LineaCompletada
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF6B6B"))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E0E0E0"));

        public bool PuedeJugar => JuegoVM.PuedeJugar && !Completada;
    }
}
