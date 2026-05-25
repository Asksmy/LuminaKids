using System;
using System.Windows;
using System.Windows.Media;
using LuminaKids.Models;
using LuminaKids.Helpers;

namespace LuminaKids
{
    public class AreaStatViewModel
    {
        public string Nombre { get; set; } = "";
        public string Icono { get; set; } = "";
        public int Valor { get; set; }
        public string ColorBarra { get; set; } = "#3498db";
        public double BarWidth { get; set; }
    }

    public class UsuarioViewModel
    {
        public Usuario Usuario { get; }
        public int Id => Usuario.Id;
        public string NombreUsuario => Usuario.NombreUsuario;
        public string NombreCompleto => Usuario.NombreCompleto;
        public string Rol => Usuario.Rol;
        public bool Activo => Usuario.Activo;
        public string? Plan => Usuario.Plan ?? "Sin Plan";
        public string? Condicion => Usuario.Condicion ?? "No especificada";
        public string Avatar => IconHelper.GetCondicionAvatar(Usuario.Condicion);

        public string StatusText => Activo ? "✅ Activo" : "❌ Inactivo";
        public Brush StatusColor => new SolidColorBrush((Color)ColorConverter.ConvertFromString(Activo ? "#27AE60" : "#E74C3C"));

        public string PagoEstado => (Usuario.PrecioPlan == 0m) ? "🆓 Gratis" : (Usuario.Pagado ? "✅ Pagado" : "⏳ Pendiente");
        public Brush PagoBg => new SolidColorBrush((Color)ColorConverter.ConvertFromString((Usuario.PrecioPlan == 0m) ? "#E3F2FD" : (Usuario.Pagado ? "#E8F5E9" : "#FFF3E0")));
        public Brush PagoFg => new SolidColorBrush((Color)ColorConverter.ConvertFromString((Usuario.PrecioPlan == 0m) ? "#1565C0" : (Usuario.Pagado ? "#2E7D32" : "#E65100")));

        public string BtnPagoText => Usuario.Pagado ? "Revocar" : "💳 Marcar Pagado";
        public Brush BtnPagoBg => new SolidColorBrush((Color)ColorConverter.ConvertFromString(Usuario.Pagado ? "#E74C3C" : "#27AE60"));

        public UsuarioViewModel(Usuario u)
        {
            Usuario = u;
        }
    }

    public class HistorialGlobalViewModel
    {
        private readonly HistorialActividad _h;
        public string NombreEstudiante { get; set; } = "";
        public string Nombre => _h.Nombre;
        public string PuntajeStr => $"{_h.Puntaje.GetValueOrDefault()}%";
        public string PuntosStr => $"+{_h.PuntosGanados} ⭐";
        public string FechaStr => _h.FechaRealizada.ToString("dd/MM HH:mm");

        public HistorialGlobalViewModel(HistorialActividad h)
        {
            _h = h;
        }
    }

    public class TopItemViewModel
    {
        public string Medalla { get; set; } = "";
        public string Nombre { get; set; } = "";
        public int Valor { get; set; }
        public bool EsPuntos { get; set; }
        public string PuntosStr => $"{Valor} pts";
        public string VecesStr => $"{Valor} veces";
    }

    public class RecompensaAdminViewModel
    {
        public Recompensa Recompensa { get; }
        public int Id => Recompensa.Id;
        public string Nombre => Recompensa.Nombre;
        public string? Descripcion => Recompensa.Descripcion;
        public string Icono => Recompensa.Icono;
        public string Categoria => Recompensa.Categoria;
        public int CostoSp => Recompensa.CostoSp;
        public string Valor => Recompensa.Valor;
        public bool Activo => Recompensa.Activo;

        public Visibility VisibilityActivo => Activo ? Visibility.Visible : Visibility.Collapsed;
        public Visibility VisibilityInactivo => Activo ? Visibility.Collapsed : Visibility.Visible;

        public string CategoriaDisplay => Categoria switch
        {
            "avatar" => "🎨 Avatar",
            "titulo" => "🏆 Título",
            "tema" => "🌈 Tema",
            "certificado" => "📜 Certificado",
            _ => Categoria
        };

        public string CostoStr => $"{CostoSp} SP";
        public string ActivoText => Activo ? "✅ Activo" : "❌ Inactivo";
        public Brush ActivoBg => new SolidColorBrush((Color)ColorConverter.ConvertFromString(Activo ? "#E8F5E9" : "#FDEDEC"));
        public Brush ActivoFg => new SolidColorBrush((Color)ColorConverter.ConvertFromString(Activo ? "#27AE60" : "#E74C3C"));

        public RecompensaAdminViewModel(Recompensa r)
        {
            Recompensa = r;
        }
    }

    public class ObservacionViewModel
    {
        private readonly Observacion _obs;
        public string NombreEstudiante => _obs.NombreEstudiante ?? "Estudiante";
        public string NombreAdmin => _obs.NombreAdmin ?? "Admin";
        public string Categoria => _obs.Categoria ?? "General";
        public string Descripcion => _obs.Descripcion ?? "";
        public DateTime Fecha => _obs.Fecha;
        public string IconoCat => IconHelper.GetCategoriaLogroIcon(Categoria);

        public ObservacionViewModel(Observacion obs)
        {
            _obs = obs;
        }
    }
}
