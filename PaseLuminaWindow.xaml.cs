using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LuminaKids.Data;
using LuminaKids.Themes;

namespace LuminaKids
{
    /// <summary>
    /// Star Pass — 20 niveles, recompensas EXCLUSIVAS (no se obtienen en la tienda):
    ///  • Avatares con prefijo "pase_" para distinguirlos de los de tienda
    ///  • Títulos con nombres únicos del pase
    ///  • Temas registrados en ThemeManager pero NO presentes en la tabla TiendaRecompensa
    /// La pestaña "Inventario" lista solo lo desbloqueado y permite equiparlo.
    /// </summary>
    public partial class PaseLuminaWindow : Window
    {
        private Models.PerfilEstudiante _perfil;
        private int _nivelMascota;
        private int _nivelReclamado;
        private bool _reclamando = false;
        private List<NivelPaseViewModel> _nivelesPase = new();
        private List<ConectorViewModel> _conectores = new();

        // ===== Definición canónica de las 20 recompensas del Star Pass =====
        // Cada nivel define: número, categoría, icono, texto, ID interno (para tipo "Avatar"/"Titulo"/"Tema")
        // Los IDs son exclusivos del pase y NO existen en TiendaRecompensa.
        private static readonly List<RecompensaPase> RECOMPENSAS = new()
        {
            new(1,  RewType.StarPoints, "⭐",  "+50 StarPoints",          "",                  50),
            new(2,  RewType.Avatar,     "🦊", "Avatar: Zorro Estelar",    "pase_zorro",        0),
            new(3,  RewType.StarPoints, "⭐",  "+100 StarPoints",         "",                  100),
            new(4,  RewType.Titulo,     "🌱", "Título: Aprendiz Lumina",  "Aprendiz Lumina",   0),
            new(5,  RewType.StarPoints, "🥚", "Eclosión Mascota +75 ⭐",  "",                  75),
            new(6,  RewType.Tema,       "🌊", "Tema: Noche de Océano",    "OceanNight",        0),
            new(7,  RewType.StarPoints, "⭐",  "+150 StarPoints",         "",                  150),
            new(8,  RewType.Avatar,     "🦋", "Avatar: Mariposa Lunar",   "pase_mariposa",     0),
            new(9,  RewType.Titulo,     "💫", "Título: Soñador Estelar",  "Soñador Estelar",   0),
            new(10, RewType.StarPoints, "⭐",  "+200 StarPoints",         "",                  200),
            new(11, RewType.Tema,       "🌌", "Tema: Aurora",             "Aurora",            0),
            new(12, RewType.Avatar,     "🐺", "Avatar: Lobo Polar",       "pase_lobo",         0),
            new(13, RewType.StarPoints, "⭐",  "+250 StarPoints",         "",                  250),
            new(14, RewType.Titulo,     "🔭", "Título: Curioso del Cosmos","Curioso del Cosmos",0),
            new(15, RewType.StarPoints, "🌟", "Evolución Final +300 ⭐",  "",                  300),
            new(16, RewType.Tema,       "✨", "Tema: Polvo de Estrellas", "Stardust",          0),
            new(17, RewType.Avatar,     "🐲", "Avatar: Dragón Cósmico",   "pase_dragon",       0),
            new(18, RewType.Titulo,     "🌠", "Título: Visionario",       "Visionario",        0),
            new(19, RewType.StarPoints, "⭐",  "+500 StarPoints",         "",                  500),
            new(20, RewType.Titulo,     "👑", "Maestro Lumina +1000 ⭐", "Maestro Lumina",    1000),
        };

        public PaseLuminaWindow(Models.PerfilEstudiante perfil)
        {
            InitializeComponent();
            _perfil = perfil;
            _nivelMascota = perfil.NivelMascota;

            CargarInterfazAsync();
        }

        private async void CargarInterfazAsync()
        {
            _nivelReclamado = await DatabaseHelper.GetStarPassNivelReclamadoAsync(_perfil.IdUsuario);

            TxtNivelActual.Text = $"Nivel {_nivelMascota}";
            TxtStarPoints.Text = $"⭐ {_perfil.StarPoints} StarPoints";

            ActualizarPanelMascota();
            GenerarNiveles();
            RefrescarProgresoGlobal();

            // BUG #1 Fix: Cargar última actividad realizada y reflejarla en el panel
            try
            {
                var ultimaActividad = await DatabaseHelper.GetUltimaActividadAsync(_perfil.IdUsuario);
                if (ultimaActividad != null)
                {
                    TxtUltimaActividadNombre.Text = ultimaActividad.Nombre;
                    TxtUltimaActividadFecha.Text = $"Completada el {ultimaActividad.FechaRealizada:dd/MM/yyyy HH:mm}";
                    PanelUltimaActividad.Visibility = Visibility.Visible;
                }
                else
                {
                    PanelUltimaActividad.Visibility = Visibility.Collapsed;
                }
            }
            catch
            {
                PanelUltimaActividad.Visibility = Visibility.Collapsed;
            }
        }

        // ============================================================
        //   PANEL MASCOTA
        // ============================================================
        private void ActualizarPanelMascota()
        {
            string tipo = _perfil.TipoMascota ?? "Dragón";
            TxtMascotaTipo.Text = tipo;

            string emoji = tipo.ToLower() switch
            {
                var t when t.Contains("buho") || t.Contains("búho") => GetEmojiBuho(_nivelMascota),
                "robot" => GetEmojiRobot(_nivelMascota),
                _       => GetEmojiDragon(_nivelMascota),
            };
            TxtMascotaEmoji.Text = emoji;

            // Sincronizar combo
            if (CmbTipoMascota != null)
            {
                int idx = tipo.ToLower() switch
                {
                    var t when t.Contains("buho") || t.Contains("búho") => 1,
                    "robot" => 2,
                    _ => 0
                };
                CmbTipoMascota.SelectedIndex = idx;
            }

            TxtMascotaNombre.Text = GetNombreMascota(tipo, _nivelMascota);
            TxtMascotaEstado.Text = GetEstadoMascota(_nivelMascota);

            // Barra XP (0% en nivel 1, 100% al alcanzar nivel 5)
            double pctMascota = Math.Min(1.0, (_nivelMascota - 1) / 4.0);
            BarXpMascota.Width = 350 * pctMascota;
            TxtXpMascota.Text = $"Nivel {Math.Min(_nivelMascota, 5)}/5";
        }

        private static string GetEmojiDragon(int n) => n switch { 1=>"🥚", 2=>"🐣", 3=>"🦎", 4=>"🐲", _=>"🐉" };
        private static string GetEmojiBuho(int n)   => n switch { 1=>"🥚", 2=>"🐣", 3=>"🦢", 4=>"🦅", _=>"🦉" };
        private static string GetEmojiRobot(int n)  => n switch { 1=>"📦", 2=>"⚙️", 3=>"🤖", 4=>"🦾", _=>"👾" };

        private static string GetNombreMascota(string tipo, int n)
        {
            string baseN = tipo.ToLower() switch
            {
                var t when t.Contains("buho") || t.Contains("búho") => "Búho",
                "robot" => "Robot",
                _ => "Dragón"
            };
            return n switch
            {
                1 => $"{baseN} (Huevo)",
                2 => $"{baseN} (Cría)",
                3 => $"{baseN} (Joven)",
                4 => $"{baseN} (Adulto)",
                _ => $"{baseN} Maestro"
            };
        }

        private static string GetEstadoMascota(int n) => n switch
        {
            1 => "Etapa: Huevo · Eclosiona en Nivel 2",
            2 => "Etapa: Cría · Crece en Nivel 3",
            3 => "Etapa: Joven · Evoluciona en Nivel 4",
            4 => "Etapa: Adulto · Forma final en Nivel 5",
            _ => "Etapa: Forma final · ¡Felicidades!"
        };

        // ============================================================
        //   GENERACIÓN DE LOS 20 NIVELES DEL CAMINO
        // ============================================================
        private void GenerarNiveles()
        {
            _nivelesPase.Clear();
            _conectores.Clear();

            foreach (var r in RECOMPENSAS)
            {
                bool yaReclamado = r.Nivel <= _nivelReclamado;
                bool puedeReclamar = !yaReclamado && r.Nivel <= _nivelMascota;
                bool bloqueado = r.Nivel > _nivelMascota;

                _nivelesPase.Add(new NivelPaseViewModel(r, _nivelMascota, _nivelReclamado));

                if (r.Nivel < RECOMPENSAS.Count)
                {
                    _conectores.Add(new ConectorViewModel
                    {
                        MostrarLinea = true,
                        ColorLinea = r.Nivel <= _nivelReclamado
                            ? new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39))
                            : new SolidColorBrush(Color.FromArgb(0x55, 0xFF, 0xFF, 0xFF))
                    });
                }
            }

            PanelNiveles.ItemsSource = null;
            PanelNiveles.ItemsSource = _nivelesPase;
            PanelBarraConectores.ItemsSource = null;
            PanelBarraConectores.ItemsSource = _conectores;
        }

        private void RefrescarProgresoGlobal()
        {
            TxtProgresoGlobal.Text = $"{_nivelReclamado} / {RECOMPENSAS.Count} niveles reclamados";
        }

        // ============================================================
        //   RECLAMAR RECOMPENSA DE UN NIVEL
        // ============================================================
        private async void BtnReclamar_Click(object sender, RoutedEventArgs e)
        {
            if (_reclamando) return;
            if (sender is not Button btn || btn.DataContext is not NivelPaseViewModel nivel) return;
            if (!nivel.PuedeReclamar) return;

            _reclamando = true;
            try
            {
                var r = nivel.Recompensa;

                // 1) Aplicar la recompensa según su tipo
                string extraMsg = "";
                int spGanados = r.StarPointsBonus;
                if (spGanados > 0)
                {
                    await DatabaseHelper.AgregarStarPointsAsync(_perfil.IdUsuario, spGanados);
                    _perfil.StarPoints += spGanados;
                }

                switch (r.Tipo)
                {
                    case RewType.Avatar:
                        await DatabaseHelper.SaveAvatarActualAsync(_perfil.IdUsuario, r.Valor);
                        _perfil.AvatarActual = r.Valor;
                        extraMsg = "\n👤 ¡Avatar equipado automáticamente!";
                        break;

                    case RewType.Titulo:
                        await DatabaseHelper.SaveTituloActualAsync(_perfil.IdUsuario, r.Valor);
                        _perfil.TituloActual = r.Valor;
                        extraMsg = $"\n👑 Título \"{r.Valor}\" equipado.";
                        break;

                    case RewType.Tema:
                        await DatabaseHelper.SaveTemaColorAsync(_perfil.IdUsuario, r.Valor);
                        _perfil.TemaColor = r.Valor;
                        ThemeManager.SetCurrent(r.Valor);
                        extraMsg = $"\n🎨 Tema \"{DisplayTema(r.Valor)}\" aplicado.";
                        break;
                }

                // 2) Persistir nivel reclamado (asume orden secuencial 1..20)
                _nivelReclamado = r.Nivel;
                await DatabaseHelper.SaveStarPassNivelReclamadoAsync(_perfil.IdUsuario, _nivelReclamado);
                await DatabaseHelper.SaveNivelMascotaAsync(_perfil.IdUsuario, _nivelMascota, _perfil.TipoMascota ?? "Dragón");

                // 3) Mensaje al usuario — pero ANTES disparamos el confeti para que
                //    se vea mientras lee el dialog. Da una sensación de fiesta.
                Confetti?.Burst(40);

                string spMsg = spGanados > 0 ? $"\n+{spGanados} ⭐ StarPoints" : "";
                LuminaDialog.Success(
                    $"¡Nivel {r.Nivel} reclamado!\n\n{r.TextoBreve}{spMsg}{extraMsg}",
                    "Recompensa Reclamada");

                // 4) Refrescar UI
                TxtStarPoints.Text = $"⭐ {_perfil.StarPoints} StarPoints";
                GenerarNiveles();
                RefrescarProgresoGlobal();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al reclamar: {ex.Message}");
            }
            finally
            {
                _reclamando = false;
            }
        }

        // ============================================================
        //   PESTAÑAS Camino / Inventario
        // ============================================================
        private void TabCamino_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            VistaCamino.Visibility = Visibility.Visible;
            VistaInventario.Visibility = Visibility.Collapsed;
            PanelMascota.Visibility = Visibility.Visible;
        }

        private void TabInventario_Checked(object sender, RoutedEventArgs e)
        {
            if (!IsLoaded) return;
            VistaCamino.Visibility = Visibility.Collapsed;
            VistaInventario.Visibility = Visibility.Visible;
            PanelMascota.Visibility = Visibility.Collapsed;
            CargarInventario();
        }

        // ============================================================
        //   CARGA DEL INVENTARIO (solo recompensas ya desbloqueadas)
        // ============================================================
        private void CargarInventario()
        {
            var desbloqueadas = RECOMPENSAS.Where(r => r.Nivel <= _nivelReclamado).ToList();

            // -- Avatares --
            var avatares = desbloqueadas.Where(r => r.Tipo == RewType.Avatar)
                .Select(r => MakeInvItem(r, _perfil.AvatarActual == r.Valor)).ToList();
            PanelInvAvatares.ItemsSource = avatares;
            TxtSinAvatares.Visibility = avatares.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // -- Títulos --
            var titulos = desbloqueadas.Where(r => r.Tipo == RewType.Titulo)
                .Select(r => MakeInvItem(r, _perfil.TituloActual == r.Valor)).ToList();
            PanelInvTitulos.ItemsSource = titulos;
            TxtSinTitulos.Visibility = titulos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            // -- Temas --
            var temas = desbloqueadas.Where(r => r.Tipo == RewType.Tema)
                .Select(r =>
                {
                    var item = MakeInvItem(r, _perfil.TemaColor == r.Valor);
                    item.Nombre = DisplayTema(r.Valor);
                    item.PreviewBrush = ThemeManager.Get(r.Valor).BackgroundBrush;
                    return item;
                }).ToList();
            PanelInvTemas.ItemsSource = temas;
            TxtSinTemas.Visibility = temas.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private InventarioItemVM MakeInvItem(RecompensaPase r, bool equipado) => new()
        {
            Id = r.Valor,
            Icono = r.Icono,
            Nombre = r.NombreCorto,
            BtnTexto = equipado ? "✓ Equipado" : "Equipar",
            BtnColor = equipado
                ? new SolidColorBrush(Color.FromRgb(0x27, 0xAE, 0x60))
                : new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39)),
            BorderColor = equipado
                ? new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39))
                : new SolidColorBrush(Color.FromArgb(0x44, 0xFF, 0xFF, 0xFF)),
            PuedeEquipar = !equipado,
        };

        private static string DisplayTema(string id) => ThemeManager.Get(id).DisplayName;

        // ============================================================
        //   HANDLERS DE EQUIPAR (desde inventario)
        // ============================================================
        private async void BtnEquiparAvatar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            try
            {
                await DatabaseHelper.SaveAvatarActualAsync(_perfil.IdUsuario, id);
                _perfil.AvatarActual = id;
                CargarInventario();
            }
            catch (Exception ex) { LuminaDialog.Error("No se pudo equipar el avatar.\n" + ex.Message); }
        }

        private async void BtnEquiparTitulo_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            try
            {
                await DatabaseHelper.SaveTituloActualAsync(_perfil.IdUsuario, id);
                _perfil.TituloActual = id;
                CargarInventario();
            }
            catch (Exception ex) { LuminaDialog.Error("No se pudo equipar el título.\n" + ex.Message); }
        }

        private async void BtnEquiparTema_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn || btn.Tag is not string id) return;
            try
            {
                await DatabaseHelper.SaveTemaColorAsync(_perfil.IdUsuario, id);
                _perfil.TemaColor = id;
                ThemeManager.SetCurrent(id);
                CargarInventario();
            }
            catch (Exception ex) { LuminaDialog.Error("No se pudo aplicar el tema.\n" + ex.Message); }
        }

        // ============================================================
        //   CAMBIO DE MASCOTA
        // ============================================================
        private async void CmbTipoMascota_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || _perfil == null || CmbTipoMascota.SelectedItem is not ComboBoxItem item) return;

            string nuevoTipo = item.Content?.ToString() ?? "🐉 Dragón";
            // Quitar emoji prefix
            string tipoSolo = nuevoTipo.Length > 2 ? nuevoTipo[2..].Trim() : nuevoTipo;

            try
            {
                _perfil.TipoMascota = tipoSolo;
                await DatabaseHelper.SaveNivelMascotaAsync(_perfil.IdUsuario, _nivelMascota, tipoSolo);
                ActualizarPanelMascota();
            }
            catch { }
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

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e) => Close();
    }

    // ============================================================
    //   MODELO: definición canónica de una recompensa del pase
    // ============================================================
    public enum RewType { StarPoints, Avatar, Titulo, Tema }

    public class RecompensaPase
    {
        public int Nivel { get; }
        public RewType Tipo { get; }
        public string Icono { get; }
        public string TextoBreve { get; }      // Lo que se muestra debajo de la card en el camino
        public string Valor { get; }           // ID del avatar / título / tema. Vacío si es StarPoints.
        public int StarPointsBonus { get; }    // SP extras además de la recompensa principal

        public RecompensaPase(int nivel, RewType tipo, string icono, string texto, string valor, int sp)
        {
            Nivel = nivel; Tipo = tipo; Icono = icono;
            TextoBreve = texto; Valor = valor; StarPointsBonus = sp;
        }

        // Nombre corto para el inventario (deriva del TextoBreve)
        public string NombreCorto => Tipo switch
        {
            RewType.Avatar => TextoBreve.Replace("Avatar: ", ""),
            RewType.Titulo => Valor,
            RewType.Tema => TextoBreve.Replace("Tema: ", ""),
            _ => TextoBreve
        };
    }

    // ============================================================
    //   VIEWMODELS PARA EL XAML
    // ============================================================
    public class NivelPaseViewModel
    {
        public RecompensaPase Recompensa { get; }
        public int Nivel => Recompensa.Nivel;
        public string NivelLabel => $"NIVEL {Recompensa.Nivel}";
        public string Icono => Recompensa.Icono;
        public string RecompensaTexto => Recompensa.TextoBreve;
        public string CategoriaTexto => Recompensa.Tipo switch
        {
            RewType.Avatar => "AVATAR",
            RewType.Titulo => "TÍTULO",
            RewType.Tema => "TEMA",
            _ => "STAR POINTS"
        };

        // Estado y colores
        public bool YaReclamado { get; }
        public bool PuedeReclamar { get; }
        public bool Bloqueado { get; }
        public string EstadoTexto => YaReclamado ? "✓ Reclamado"
            : PuedeReclamar ? "Reclamar"
            : Bloqueado ? "Bloqueado"
            : "Pendiente";

        public Visibility LockVisibility => Bloqueado ? Visibility.Visible : Visibility.Collapsed;

        public Brush ColorFondo => Recompensa.Tipo switch
        {
            RewType.Avatar => new SolidColorBrush(Color.FromRgb(0x2A, 0x4A, 0x7C)),
            RewType.Titulo => new SolidColorBrush(Color.FromRgb(0x4A, 0x3A, 0x6E)),
            RewType.Tema => new SolidColorBrush(Color.FromRgb(0x1F, 0x4D, 0x68)),
            _ => new SolidColorBrush(Color.FromRgb(0x2A, 0x3D, 0x5E))
        };

        public Brush ColorBorde => YaReclamado
            ? new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39))
            : PuedeReclamar
                ? new SolidColorBrush(Color.FromRgb(0x5D, 0xAD, 0xE2))
                : new SolidColorBrush(Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));

        public Brush ColorBadge => Recompensa.Tipo switch
        {
            RewType.Avatar => new SolidColorBrush(Color.FromRgb(0x3E, 0x77, 0xC0)),
            RewType.Titulo => new SolidColorBrush(Color.FromRgb(0x8E, 0x5F, 0xCD)),
            RewType.Tema   => new SolidColorBrush(Color.FromRgb(0x16, 0xA0, 0x85)),
            _ => new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39))
        };

        public bool EsPendiente => !YaReclamado && !PuedeReclamar && !Bloqueado;

        public Brush ColorBoton => YaReclamado
            ? new SolidColorBrush(Color.FromRgb(0x27, 0xAE, 0x60))
            : PuedeReclamar
                ? new SolidColorBrush(Color.FromRgb(0xF8, 0xB7, 0x39))
                : new SolidColorBrush(Color.FromRgb(0x55, 0x6E, 0x8E));

        public Brush ColorTextoTitulo => new SolidColorBrush(Colors.White);

        public NivelPaseViewModel(RecompensaPase r, int nivelMascota, int nivelReclamado)
        {
            Recompensa = r;
            YaReclamado = r.Nivel <= nivelReclamado;
            // Solo el SIGUIENTE nivel tras el último reclamado puede reclamarse.
            // Evita que reclamar nivel 5 marque automáticamente los niveles 1-4 como reclamados.
            PuedeReclamar = !YaReclamado && r.Nivel == nivelReclamado + 1 && r.Nivel <= nivelMascota;
            Bloqueado = r.Nivel > nivelMascota;
        }
    }

    public class ConectorViewModel
    {
        public bool MostrarLinea { get; set; }
        public Brush ColorLinea { get; set; } = Brushes.Transparent;
    }

    public class InventarioItemVM
    {
        public string Id { get; set; } = "";
        public string Icono { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string BtnTexto { get; set; } = "Equipar";
        public Brush BtnColor { get; set; } = Brushes.Gray;
        public Brush BorderColor { get; set; } = Brushes.Transparent;
        public Brush PreviewBrush { get; set; } = Brushes.Transparent;
        public bool PuedeEquipar { get; set; }
    }
}
