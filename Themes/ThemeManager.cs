using System;
using System.Collections.Generic;
using System.Windows.Media;

namespace LuminaKids.Themes
{
    /// <summary>
    /// Paleta de un tema visual. Todos los colores son pre-computados;
    /// las ventanas leen estas propiedades para pintar fondo, sidebar y acentos.
    /// </summary>
    public class LuminaTheme
    {
        public string Id { get; init; } = "";          // Identificador único — coincide con TiendaRecompensa.valor
        public string DisplayName { get; init; } = ""; // Para UI: "🌈 Arcoíris", etc.

        // Propiedades de la tienda para sincronización
        public int CostoSp { get; init; } = 0;
        public string Icono { get; init; } = "";
        public string Descripcion { get; init; } = "";

        // Fondo principal (workspace donde van las cards)
        public Brush BackgroundBrush { get; init; } = Brushes.Black;
        // Sidebar
        public Brush SidebarBrush { get; init; } = Brushes.Black;
        // Color de las estrellas estáticas del StarFieldCanvas
        public Color StarColor { get; init; } = Colors.White;
        // Acento principal — usado en botones primarios, bordes destacados, glow
        public Color AccentColor { get; init; } = Color.FromRgb(0xF8, 0xB7, 0x39);
        // Acento secundario — para badges, contadores
        public Color AccentSecondary { get; init; } = Color.FromRgb(0xFF, 0x9F, 0x7A);
        // Foreground para el texto sobre el sidebar (true = oscuro/negro, false = claro/blanco)
        public bool SidebarIsLight { get; init; } = false;
        // Foreground para el texto sobre el fondo PRINCIPAL del contenido (cards, headers, etc.)
        public bool ContentIsLight { get; init; } = false;
    }

    /// <summary>
    /// Registro estático de los 7 temas tipo Spicetify.
    /// Uso típico:
    ///   var t = ThemeManager.Get("Galaxy");
    ///   StarField.BackgroundBrush = t.BackgroundBrush;
    /// </summary>
    public static class ThemeManager
    {
        // ===== DEFINICIONES (declaradas ANTES de Current para evitar problema de orden de inicialización estática) =====
        public static readonly Dictionary<string, LuminaTheme> Themes = new(StringComparer.OrdinalIgnoreCase)
        {
            // 1) BASE — Claro (blanco/azulito brillante)
            ["Base"] = new LuminaTheme
            {
                Id = "Base", DisplayName = "🌞 Modo Claro",
                CostoSp = 0, Icono = "🌞", Descripcion = "Tema luminoso y limpio por defecto.",
                BackgroundBrush = MakeVerticalGradient("#FFFFFF", "#EAF4FC", "#D0E7F9"),
                SidebarBrush = MakeGradient("#F0F8FF", "#FFFFFF"),
                StarColor = Color.FromRgb(0x8C, 0xAF, 0xD4),
                AccentColor = Color.FromRgb(0xF8, 0xB7, 0x39),
                AccentSecondary = Color.FromRgb(0xFF, 0x9F, 0x7A),
                SidebarIsLight = true,
                ContentIsLight = true,
            },

            // 1.5) DARK — Oscuro (antiguo Base espacial)
            ["Dark"] = new LuminaTheme
            {
                Id = "Dark", DisplayName = "🌙 Modo Noche",
                CostoSp = 0, Icono = "🌙", Descripcion = "Tema oscuro para cuidar la vista.",
                BackgroundBrush = MakeVerticalGradient("#000000", "#040914", "#11223D"),
                SidebarBrush = MakeVerticalGradient("#000000", "#02050A"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xF8, 0xB7, 0x39),
                AccentSecondary = Color.FromRgb(0xFF, 0x9F, 0x7A),
                SidebarIsLight = false,
            },

            // 2) COTTON CANDY — rosa/púrpura pastel
            ["CottonCandy"] = new LuminaTheme
            {
                Id = "CottonCandy", DisplayName = "🍭 Algodón de Azúcar",
                CostoSp = 100, Icono = "🍭", Descripcion = "Rosa y púrpura pastel como dulce de feria.",
                BackgroundBrush = MakeVerticalGradient("#F46CBA", "#9A75D5", "#5A94E0"),
                SidebarBrush = MakeVerticalGradient("#D85CA3", "#8262B8"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0xFF, 0x9F, 0xC9),
                SidebarIsLight = false,
            },

            // 3) FOREST — verde bosque oscuro
            ["Forest"] = new LuminaTheme
            {
                Id = "Forest", DisplayName = "🌲 Bosque",
                CostoSp = 50, Icono = "🌲", Descripcion = "Verdes profundos inspirados en la naturaleza.",
                BackgroundBrush = MakeVerticalGradient("#020805", "#0B2517", "#14432A"),
                SidebarBrush = MakeVerticalGradient("#010503", "#081A10"),
                StarColor = Color.FromRgb(0xE0, 0xFF, 0xE6),
                AccentColor = Color.FromRgb(0x4C, 0xC9, 0x6E),
                AccentSecondary = Color.FromRgb(0xA6, 0xE2, 0x2E),
                SidebarIsLight = false,
            },

            // 4) GALAXY — morado profundo
            ["Galaxy"] = new LuminaTheme
            {
                Id = "Galaxy", DisplayName = "🌌 Galaxia",
                CostoSp = 75, Icono = "🌌", Descripcion = "Morado intenso con estrellas brillantes.",
                BackgroundBrush = MakeVerticalGradient("#180D7C", "#6320A1", "#AC32C6"),
                SidebarBrush = MakeVerticalGradient("#100858", "#451670"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0xA1, 0x7B, 0xFF),
                SidebarIsLight = false,
            },

            // 5) ORANGE — naranja cálido
            ["Orange"] = new LuminaTheme
            {
                Id = "Orange", DisplayName = "🍊 Naranja",
                CostoSp = 150, Icono = "🍊", Descripcion = "Cálido y enérgico color naranja.",
                BackgroundBrush = MakeVerticalGradient("#1E1307", "#80511F", "#E38F38"),
                SidebarBrush = MakeVerticalGradient("#140C04", "#5A3815"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0xFF, 0xB1, 0x60),
                SidebarIsLight = false,
            },

            // 6) SKY — azul cielo
            ["Sky"] = new LuminaTheme
            {
                Id = "Sky", DisplayName = "☁️ Cielo",
                CostoSp = 50, Icono = "☁️", Descripcion = "Azul claro y relajante como el cielo.",
                BackgroundBrush = MakeVerticalGradient("#295EB5", "#4596D4", "#60CBF1"),
                SidebarBrush = MakeVerticalGradient("#1C4280", "#306994"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0x85, 0xC1, 0xE9),
                SidebarIsLight = false,
            },

            // 7) SUNRISE — naranja-rojo amanecer
            ["Sunrise"] = new LuminaTheme
            {
                Id = "Sunrise", DisplayName = "🌅 Amanecer",
                CostoSp = 75, Icono = "🌅", Descripcion = "Tonos naranjas y rojos cálidos del amanecer.",
                BackgroundBrush = MakeVerticalGradient("#FE9641", "#FB6C41", "#F84041"),
                SidebarBrush = MakeVerticalGradient("#B3692D", "#B04B2D"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0xFF, 0xC0, 0x80),
                SidebarIsLight = false,
            },

            // ===== TEMAS EXCLUSIVOS DEL STAR PASS =====
            // No se venden en la tienda; solo se obtienen progresando en el pase.

            // 8) OCEAN NIGHT — azul océano profundo con dorado (nivel 6 del pase)
            ["OceanNight"] = new LuminaTheme
            {
                Id = "OceanNight", DisplayName = "🌊 Noche de Océano",
                CostoSp = 100, Icono = "🌊", Descripcion = "Tema exclusivo del Star Pass con hermosos tonos marinos.",
                BackgroundBrush = MakeVerticalGradient("#0A1330", "#142B5C", "#1E3A6E"),
                SidebarBrush = MakeVerticalGradient("#0F2147", "#1B2F5A"),
                StarColor = Color.FromRgb(0xB8, 0xD4, 0xF0),
                AccentColor = Color.FromRgb(0xF8, 0xB7, 0x39),
                AccentSecondary = Color.FromRgb(0x5D, 0xAD, 0xE2),
                SidebarIsLight = false,
            },

            // 9) AURORA — verdes y violetas iridiscentes (nivel 11)
            ["Aurora"] = new LuminaTheme
            {
                Id = "Aurora", DisplayName = "✨ Aurora",
                CostoSp = 150, Icono = "✨", Descripcion = "Espectáculo celestial con verdes y violetas iridiscentes.",
                BackgroundBrush = MakeVerticalGradient("#0B2438", "#1B5E70", "#5E4B8B"),
                SidebarBrush = MakeVerticalGradient("#142B5C", "#2D1B4E"),
                StarColor = Color.FromRgb(0xCC, 0xFF, 0xE6),
                AccentColor = Color.FromRgb(0x7A, 0xF2, 0xB4),
                AccentSecondary = Color.FromRgb(0xB8, 0x8B, 0xF0),
                SidebarIsLight = false,
            },

            // 10) STARDUST — magenta cósmico con destellos (nivel 16)
            ["Stardust"] = new LuminaTheme
            {
                Id = "Stardust", DisplayName = "⭐ Polvo de Estrellas",
                CostoSp = 200, Icono = "⭐", Descripcion = "Magenta cósmico con destellos estelares brillantes.",
                BackgroundBrush = MakeVerticalGradient("#2D0F4E", "#5C1E7A", "#8E4DAA"),
                SidebarBrush = MakeVerticalGradient("#1F0B3D", "#4A1B6E"),
                StarColor = Color.FromRgb(0xFF, 0xE6, 0xFF),
                AccentColor = Color.FromRgb(0xFF, 0xD8, 0x6E),
                AccentSecondary = Color.FromRgb(0xFF, 0x9F, 0xE5),
                SidebarIsLight = false,
            },

            // ===== TEMAS DE TIENDA (NUEVOS) =====

            // 11) RAINBOW — arcoíris vertical vibrante
            ["Rainbow"] = new LuminaTheme
            {
                Id = "Rainbow", DisplayName = "🌈 Arcoíris",
                CostoSp = 100, Icono = "🌈", Descripcion = "Explosión vibrante de colores del arcoíris.",
                BackgroundBrush = MakeVerticalGradient("#CC1133", "#CC5511", "#BB8800", "#118833", "#1155CC", "#7711CC"),
                SidebarBrush = MakeVerticalGradient("#8B1C8B", "#4A0080"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xD7, 0x00),
                AccentSecondary = Color.FromRgb(0xFF, 0xFF, 0xFF),
                SidebarIsLight = false,
            },

            // 12) PURE GOLD — lujo dorado oscuro
            ["PureGold"] = new LuminaTheme
            {
                Id = "PureGold", DisplayName = "👑 Oro Puro",
                CostoSp = 250, Icono = "👑", Descripcion = "Lujo dorado y brillante digno de un rey.",
                BackgroundBrush = MakeVerticalGradient("#0D0800", "#261A00", "#4A3000"),
                SidebarBrush = MakeVerticalGradient("#1A0F00", "#33220A"),
                StarColor = Color.FromRgb(0xFF, 0xD7, 0x00),
                AccentColor = Color.FromRgb(0xFF, 0xD7, 0x00),
                AccentSecondary = Color.FromRgb(0xDA, 0xA5, 0x20),
                SidebarIsLight = false,
            },

            // 13) NEON — negro con neón eléctrico
            ["Neon"] = new LuminaTheme
            {
                Id = "Neon", DisplayName = "⚡ Neón",
                CostoSp = 150, Icono = "⚡", Descripcion = "Negro profundo con acentos eléctricos neón.",
                BackgroundBrush = MakeVerticalGradient("#000000", "#020A0A", "#040F10"),
                SidebarBrush = MakeVerticalGradient("#000000", "#020808"),
                StarColor = Color.FromRgb(0x00, 0xFF, 0x88),
                AccentColor = Color.FromRgb(0x00, 0xFF, 0xCC),
                AccentSecondary = Color.FromRgb(0xFF, 0x00, 0xAA),
                SidebarIsLight = false,
            },

            // 14) CANDY — rosa-lila-índigo saturado
            ["Candy"] = new LuminaTheme
            {
                Id = "Candy", DisplayName = "🍬 Dulces",
                CostoSp = 120, Icono = "🍬", Descripcion = "Rosa, lila e índigo dulce y muy saturado.",
                BackgroundBrush = MakeVerticalGradient("#FF1168", "#CC20E0", "#5A3FF7"),
                SidebarBrush = MakeVerticalGradient("#CC0055", "#8B10A0"),
                StarColor = Colors.White,
                AccentColor = Color.FromRgb(0xFF, 0xEB, 0x3B),
                AccentSecondary = Color.FromRgb(0x69, 0xF0, 0xAE),
                SidebarIsLight = false,
            },

            // 15) LAVA — volcán oscuro rojo-naranja
            ["Lava"] = new LuminaTheme
            {
                Id = "Lava", DisplayName = "🌋 Lava",
                CostoSp = 180, Icono = "🌋", Descripcion = "Volcán oscuro con tonos de lava ardiente.",
                BackgroundBrush = MakeVerticalGradient("#0D0000", "#2E0A00", "#6B1500"),
                SidebarBrush = MakeVerticalGradient("#1A0000", "#3D0A00"),
                StarColor = Color.FromRgb(0xFF, 0x6B, 0x35),
                AccentColor = Color.FromRgb(0xFF, 0x45, 0x00),
                AccentSecondary = Color.FromRgb(0xFF, 0x8C, 0x00),
                SidebarIsLight = false,
            },

            // 16) ARCTIC — hielo azul claro
            ["Arctic"] = new LuminaTheme
            {
                Id = "Arctic", DisplayName = "❄️ Ártico",
                CostoSp = 80, Icono = "❄️", Descripcion = "Hielo azul claro, refrescante y limpio.",
                BackgroundBrush = MakeVerticalGradient("#E0F4FF", "#B8DFFF", "#8ECFFF"),
                SidebarBrush = MakeVerticalGradient("#C8E8FF", "#A0CFFF"),
                StarColor = Color.FromRgb(0x6C, 0xAF, 0xD4),
                AccentColor = Color.FromRgb(0x00, 0x77, 0xCC),
                AccentSecondary = Color.FromRgb(0x00, 0xAA, 0xFF),
                SidebarIsLight = true,
                ContentIsLight = true,
            },

            // 17) MIDNIGHT CHERRY — oscuro profundo con cereza
            ["MidnightCherry"] = new LuminaTheme
            {
                Id = "MidnightCherry", DisplayName = "🍒 Cereza Medianoche",
                CostoSp = 130, Icono = "🍒", Descripcion = "Oscuro profundo con acentos de cereza dulce.",
                BackgroundBrush = MakeVerticalGradient("#0A0005", "#1C0010", "#380020"),
                SidebarBrush = MakeVerticalGradient("#0F0008", "#280018"),
                StarColor = Color.FromRgb(0xFF, 0x99, 0x99),
                AccentColor = Color.FromRgb(0xFF, 0x33, 0x66),
                AccentSecondary = Color.FromRgb(0xFF, 0x66, 0x99),
                SidebarIsLight = false,
            },
        };

        // ===== Estado y API pública =====

        // Tema actualmente aplicado a la sesión (sirve a otras ventanas que se abren).
        // OJO: Themes ya está inicializado arriba, así que aquí ya podemos referenciarlo.
        public static LuminaTheme Current { get; private set; } = Themes["Base"];

        /// <summary>Cambia el tema activo. Las ventanas que ya están abiertas deben
        /// suscribirse a <see cref="ThemeChanged"/> para refrescar su UI.</summary>
        public static event EventHandler? ThemeChanged;

        public static void SetCurrent(string? themeId)
        {
            var t = Get(themeId);
            if (t.Id == Current.Id) return;
            Current = t;
            ThemeChanged?.Invoke(null, EventArgs.Empty);
        }

        /// <summary>Devuelve el tema con ese ID; si no existe (o es null) devuelve "Base".</summary>
        public static LuminaTheme Get(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return Themes["Base"];

            // Compatibilidad con hexcolors viejos guardados en BD: si vino "#XXXXXX" cae a Base.
            if (id.StartsWith("#")) return Themes["Base"];

            return Themes.TryGetValue(id, out var t) ? t : Themes["Base"];
        }

        // ===== Helpers =====
        private static LinearGradientBrush MakeGradient(params string[] hex)
        {
            var b = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 1) };
            for (int i = 0; i < hex.Length; i++)
                b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(hex[i])!, (double)i / (hex.Length - 1)));
            b.Freeze();
            return b;
        }

        private static LinearGradientBrush MakeVerticalGradient(params string[] hex)
        {
            var b = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(0, 1) };
            for (int i = 0; i < hex.Length; i++)
                b.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(hex[i])!, (double)i / (hex.Length - 1)));
            b.Freeze();
            return b;
        }

    }
}
