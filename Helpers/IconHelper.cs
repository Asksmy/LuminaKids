namespace LuminaKids.Helpers
{
    public static class IconHelper
    {
        public static string GetAreaIcon(string? area) => (area?.ToLower()) switch
        {
            "matematicas" => "📐",
            "lectura" => "📖",
            "ciencias" => "🔬",
            "creatividad" => "🎨",
            "socio-emocional" => "💙",
            "motricidad" => "🏃",
            _ => "📚"
        };

        public static string GetMascotaAvatar(string? tipo, int nivel)
        {
            string t = tipo?.ToLower() ?? "dragon";

            // Etapa 1 — Huevo (Nivel 1-2): diferente por tipo pero todos son huevos
            if (nivel <= 2)
            {
                return t switch
                {
                    "b\u00faho" or "buho" => "🥚",  // huevo blanco
                    "robot"          => "📦",  // caja/módulo ensamblándose
                    _                => "🥚"   // huevo (dragón)
                };
            }

            // Etapa 2 — Eclosionando (Nivel 3-4): asoma la cabeza
            if (nivel <= 4)
            {
                return t switch
                {
                    "b\u00faho" or "buho" => "🐣",  // pollito saliendo (bebé búho)
                    "robot"          => "⚙️",  // engranaje (robot ensamblándose)
                    _                => "🐣"   // dragón bebé saliendo
                };
            }

            // Etapa 3 — Joven (Nivel 5-9): forma reconocible pero pequeña
            if (nivel <= 9)
            {
                return t switch
                {
                    "b\u00faho" or "buho" => "🦉",  // búho joven
                    "robot"          => "🤖",  // robot básico
                    _                => "🦎"   // lagartija/dragón joven
                };
            }

            // Etapa 4 — Adulto Máximo (Nivel 10+)
            return t switch
            {
                "b\u00faho" or "buho" => "🦅",  // búho adulto / águila
                "robot"          => "🤖",  // robot completo
                _                => "🐉"   // dragón adulto
            };
        }

        public static string GetAvatarActualEmoji(string? avatarId)
        {
            if (string.IsNullOrEmpty(avatarId)) return "";
            
            string lower = avatarId.ToLower();
            if (lower.Contains("rey")) return "🤴";
            if (lower.Contains("blade")) return "🛸";

            return lower switch
            {
                "pase_zorro" => "🦊",
                "pase_mariposa" => "🦋",
                "pase_lobo" => "🐺",
                "pase_dragon" => "🐲",
                _ => avatarId
            };
        }

        public static string GetAreaColor(string? area) => (area?.ToLower()) switch
        {
            "matematicas" => "#7078E0",
            "lectura" => "#85C1E9",
            "ciencias" => "#B1D494",
            "creatividad" => "#E388B2",
            "socio-emocional" => "#8CB4E6",
            "motricidad" => "#FF9F7A",
            _ => "#F8B739"
        };

        public static string GetTipoIcon(string? tipo) => (tipo?.ToLower()) switch
        {
            "rompecabezas" => "🧩",
            "memoria" => "🧠",
            "calculo" => "🔢",
            "logica" => "💡",
            "lectura" => "📚",
            "reconocimiento emocional" => "😊",
            "motricidad" => "🖱️",
            "juego de rol" => "🎭",
            _ => "🎮"
        };

        public static string GetLogroIcon(string? nombre) => (nombre?.ToLower()) switch
        {
            "primera estrella" => "⭐",
            "estudiante dedicado" => "📖",
            "maestro del saber" => "🎓",
            "genio en accion" => "🧠",
            "racha de 3" => "🔥",
            "semana perfecta" => "🌟",
            "imparable" => "💪",
            "leyenda" => "👑",
            "coleccionista 50" => "💎",
            "coleccionista 200" => "🏆",
            "coleccionista 500" => "🌈",
            "estrella maxima" => "✨",
            _ => "🏅"
        };

        public static string GetNivelStars(string? nivel) => (nivel?.ToLower()) switch
        {
            "facil" => "★☆☆",
            "medio" => "★★☆",
            "dificil" => "★★★",
            _ => "★☆☆"
        };

        public static string GetActividadIcon(string? nombre) => (nombre?.ToLower()) switch
        {
            var n when n != null && n.Contains("suma") => "➕",
            var n when n != null && n.Contains("resta") => "➖",
            var n when n != null && n.Contains("multiplica") => "✖️",
            var n when n != null && n.Contains("rompecabezas num") => "🧩",
            var n when n != null && n.Contains("secuencia") => "💡",
            var n when n != null && n.Contains("comprensiva") => "📖",
            var n when n != null && n.Contains("vocales") => "🅰️",
            var n when n != null && n.Contains("oracion") => "✏️",
            var n when n != null && n.Contains("memorama de letras") => "🔤",
            var n when n != null && n.Contains("sinonimo") => "📝",
            var n when n != null && n.Contains("animales") => "🐾",
            var n when n != null && n.Contains("cuerpo") => "🦴",
            var n when n != null && n.Contains("planeta") => "🌍",
            var n when n != null && n.Contains("naturaleza") => "🌿",
            var n when n != null && n.Contains("estados del agua") => "💧",
            var n when n != null && n.Contains("colores") && n.Contains("arcoiris") => "🌈",
            var n when n != null && n.Contains("mezcla") => "🎨",
            var n when n != null && n.Contains("geometrica") => "🔷",
            var n when n != null && n.Contains("musical") => "🎵",
            var n when n != null && n.Contains("emociones") => "😊",
            var n when n != null && n.Contains("harias") => "🤔",
            var n when n != null && n.Contains("saludar") => "👋",
            var n when n != null && n.Contains("pedir") => "🙋",
            var n when n != null && n.Contains("musica") => "🎶",
            var n when n != null && n.Contains("click") => "🖱️",
            var n when n != null && n.Contains("arrastra") => "👆",
            var n when n != null && n.Contains("laberinto") => "🏁",
            var n when n != null && n.Contains("trazado") => "✍️",
            var n when n != null && n.Contains("estrella") => "⭐",
            var n when n != null && n.Contains("divisi") => "➗",
            var n when n != null && n.Contains("problema") => "🧮",
            var n when n != null && n.Contains("gram") => "✏️",
            var n when n != null && n.Contains("vocabulario") => "📝",
            var n when n != null && n.Contains("sistema solar") => "🪐",
            var n when n != null && n.Contains("ecosistema") => "🌳",
            var n when n != null && n.Contains("cuerpo humano avanzado") => "🫀",
            var n when n != null && n.Contains("patron") => "🔷",
            var n when n != null && (n.Contains("teoria") && n.Contains("color")) => "🎨",
            var n when n != null && n.Contains("conflicto") => "🤝",
            var n when n != null && n.Contains("empat") => "💕",
            var n when n != null && n.Contains("coordinaci") => "🤸",
            var n when n != null && n.Contains("precisi") => "🎯",
            _ => "🎮"
        };

        public static string GetCondicionAvatar(string? condicion) => (condicion?.ToLower()) switch
        {
            "desarrollo tipico" => "👦",
            "dislexia leve" or "dislexia moderada" => "📚",
            "tdah" => "⚡",
            "autismo nivel 1" or "autismo nivel 2" => "🌟",
            "sindrome de down" => "💙",
            "hipoacusia leve" => "👂",
            "discapacidad visual parcial" => "👁️",
            "discapacidad motora leve" => "🏃",
            "retraso en el lenguaje" => "💬",
            _ => "👶"
        };

        public static string GetCategoriaLogroIcon(string? cat) => (cat?.ToLower()) switch
        {
            "academico" => "📚",
            "constancia" => "🔥",
            "social" => "💙",
            "explorador" => "🌟",
            _ => "🏅"
        };

        public static string GetRecompensaIcon(string? nombre, string? categoria, string? fallbackIcon)
        {
            string n = nombre?.ToLower() ?? "";
            string c = categoria?.ToLower() ?? "";

            if (c == "avatar") {
                if (n.Contains("astronauta")) return "👨‍🚀";
                if (n.Contains("superh\u00e9roe") || n.Contains("superheroe")) return "🦸‍♂️";
                if (n.Contains("unicornio")) return "🦄";
                if (n.Contains("robot")) return "🤖";
                if (n.Contains("drag\u00f3n") || n.Contains("dragon")) return "🐉";
                if (n.Contains("mago")) return "🧙‍♂️";
                if (n.Contains("princesa")) return "👸";
                if (n.Contains("rey")) return "🤴";
                if (n.Contains("ninja")) return "🥷";
                if (n.Contains("blade")) return "🛸";
                if (n.Contains("lobo")) return "🐺";
                if (n.Contains("zorro")) return "🦊";
                if (n.Contains("mariposa")) return "🦋";
                if (n.Contains("le\u00f3n") || n.Contains("leon")) return "🦁";
                if (n.Contains("f\u00e9nix") || n.Contains("fenix")) return "🔥";
                if (!string.IsNullOrEmpty(fallbackIcon)) return fallbackIcon;
                return "👤";
            }
            if (c == "titulo") {
                if (n.Contains("principiante")) return "🌱";
                if (n.Contains("explorador")) return "🧭";
                if (n.Contains("sabio")) return "🦉";
                if (n.Contains("maestro")) return "👑";
                if (n.Contains("leyenda")) return "🌟";
                if (n.Contains("campe\u00f3n") || n.Contains("campeon")) return "🏆";
                if (n.Contains("experto")) return "🧠";
                if (n.Contains("estrella")) return "⭐";
                if (n.Contains("genio")) return "💡";
                return "🏅";
            }
            if (c == "tema") {
                if (!string.IsNullOrEmpty(fallbackIcon) && fallbackIcon != "??" && fallbackIcon != "?")
                    return fallbackIcon;

                if (n.Contains("claro")) return "🌞";
                if (n.Contains("noche")) return "🌙";
                if (n.Contains("azul") || n.Contains("oc\u00e9ano") || n.Contains("oceano")) return "🌊";
                if (n.Contains("verde") || n.Contains("bosque") || n.Contains("menta")) return "🌲";
                if (n.Contains("galaxia")) return "🌌";
                if (n.Contains("amanecer")) return "🌅";
                if (n.Contains("algod\u00f3n") || n.Contains("az\u00facar") || n.Contains("dulce") || n.Contains("algodon")) return "🍭";
                if (n.Contains("arcoiris") || n.Contains("arco\u00edris")) return "🌈";
                if (n.Contains("oro") || n.Contains("gold")) return "👑";
                if (n.Contains("lava")) return "🌋";
                if (n.Contains("artico") || n.Contains("\u00e1rtico")) return "❄️";
                if (n.Contains("neon") || n.Contains("ne\u00f3n")) return "⚡";
                if (n.Contains("cereza") || n.Contains("cherry")) return "🍒";
                if (n.Contains("naranja")) return "🍊";
                if (n.Contains("aurora")) return "✨";
                if (n.Contains("estrellas") || n.Contains("stardust")) return "⭐";
                return "🎨";
            }
            if (c == "certificado") {
                return "📜";
            }

            if (fallbackIcon != null && fallbackIcon.Contains("?")) return "🎁";
            return fallbackIcon ?? "🎁";
        }
    }
}
