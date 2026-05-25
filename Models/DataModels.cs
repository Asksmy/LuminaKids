using System;
using System.Collections.Generic;

namespace LuminaKids.Models
{
    public class Usuario
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Apellido { get; set; } = "";
        public string NombreUsuario { get; set; } = "";
        public string Correo { get; set; } = "";
        public string Contrasena { get; set; } = "";
        public string Rol { get; set; } = "estudiante";
        public string? Condicion { get; set; }
        public string? Plan { get; set; }
        public bool Activo { get; set; } = true;
        public bool Pagado { get; set; } = false;
        public decimal PrecioPlan { get; set; } = 0;
        public DateTime FechaRegistro { get; set; } = DateTime.Now;
        public int? GradoEscolar { get; set; }
        public string? CorreoPadre { get; set; }
        public string NombreCompleto => $"{Nombre} {Apellido}";
        public bool RequierePago => PrecioPlan > 0 && !Pagado;
    }


    public class PerfilEstudiante
    {
        public int IdPerfil { get; set; }
        public int IdUsuario { get; set; }
        public int StarPoints { get; set; }
        public int ExperienciaXp { get; set; }
        public int NivelActual { get; set; }
        public int RachaDias { get; set; }
        public DateTime? UltimaActividad { get; set; }
        public int PuntosHistoricos { get; set; }
        public string? AvatarActual { get; set; }
        public string? TituloActual { get; set; }
        public string? TemaColor { get; set; }
        public int PuntosCanjeados => PuntosHistoricos - StarPoints;
        // Escalado progresivo: Nivel 1=100XP, Nivel 2=300XP, Nivel 3=600XP, etc.
        // Fórmula: Nivel = floor((-1 + sqrt(1 + 8*xp/100)) / 2) + 1
        public int NivelMascota
        {
            get
            {
                if (ExperienciaXp < 100) return 1;
                int nivel = (int)((-1 + System.Math.Sqrt(1 + 8.0 * ExperienciaXp / 100.0)) / 2.0) + 1;
                return System.Math.Max(1, nivel);
            }
        }
        public int XpParaSiguienteNivel => (NivelMascota * (NivelMascota + 1) / 2) * 100;
        public int XpNivelAnterior => ((NivelMascota - 1) * NivelMascota / 2) * 100;
        public string TipoMascota { get; set; } = "Dragon";
    }

    public class Recompensa
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string Icono { get; set; } = "";
        public string Categoria { get; set; } = "";
        public int CostoSp { get; set; }
        public string Valor { get; set; } = "";
        public bool Activo { get; set; } = true;
        public bool YaCanjeada { get; set; }
    }

    public class AreaAprendizaje
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
        public string Icono { get; set; } = "";
        public string? ColorHex { get; set; }
    }

    public class MateriaEstudiante
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public int IdArea { get; set; }
        public string NombreArea { get; set; } = "";
        public string Icono { get; set; } = "";
    }

    public class Actividad
    {
        public int Id { get; set; }
        public string Tipo { get; set; } = "";
        public string Area { get; set; } = "";
        public int IdArea { get; set; }       // Nuevo: usado por el sistema adaptativo
        public string Nivel { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string Icono { get; set; } = "";
        public int PuntosBase { get; set; }
        public int XpBase { get; set; }
        public int? TiempoSegundos { get; set; }
    }

    public class HistorialActividad
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public int IdActividad { get; set; }
        public string Nombre { get; set; } = "";
        public DateTime FechaRealizada { get; set; }
        public int PuntosGanados { get; set; }
        public int XpGanado { get; set; }
        public int? Puntaje { get; set; }
        public bool Completada { get; set; }
        public int? TiempoUsadoSeg { get; set; }
    }

    public class Logro
    {
        public int Id { get; set; }
        public string Categoria { get; set; } = "";
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string Icono { get; set; } = "";
        public int PuntosReward { get; set; }
        public bool EsSecreto { get; set; }
    }

    public class XpPorArea
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public int IdArea { get; set; }
        public string Area { get; set; } = "";
        public string Icono { get; set; } = "";
        public int Experiencia { get; set; }
    }

    public class Observacion
    {
        public int Id { get; set; }
        public int IdEstudiante { get; set; }
        public int IdAdmin { get; set; }
        public string NombreEstudiante { get; set; } = "";
        public string NombreAdmin { get; set; } = "";
        public string Descripcion { get; set; } = "";
        public DateTime Fecha { get; set; }
        public string? Categoria { get; set; }
    }

    public class EstadisticasEstudiante
    {
        public int TotalActividades { get; set; }
        public int PuntosTotales { get; set; }
        public int XpTotal { get; set; }
        public int Nivel { get; set; }
        public int RachaActual { get; set; }
        public string AreaFavorita { get; set; } = "";
        public List<XpPorArea> XpPorAreas { get; set; } = new();
        public List<Logro> Logros { get; set; } = new();
    }

    public class RecuperacionContrasena
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public string Codigo { get; set; } = "";
        public DateTime FechaSolicitud { get; set; }
        public DateTime FechaExpiracion { get; set; }
        public bool Usado { get; set; }
    }

    public class MisionEstudiante
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public DateTime Fecha { get; set; }
        public string Descripcion { get; set; } = "";
        public string TipoObjetivo { get; set; } = "";
        public int CantidadObjetivo { get; set; }
        public int CantidadActual { get; set; }
        public int PuntosRecompensa { get; set; }
        public bool Completada { get; set; }
        
        public string ProgresoStr => $"{CantidadActual}/{CantidadObjetivo}";
        public double ProgresoPct => CantidadObjetivo == 0 ? 0 : (double)CantidadActual / CantidadObjetivo * 100;
        public string RecompensaStr => $"+{PuntosRecompensa}⭐";
    }

    public class NotificacionEstudiante
    {
        public int Id { get; set; }
        public int IdUsuario { get; set; }
        public string Mensaje { get; set; } = "";
        public int PuntosRegalo { get; set; }
        public bool Leida { get; set; }
        public DateTime Fecha { get; set; }
    }

    public class PreguntaEducativa
    {
        public int IdPregunta { get; set; }
        public int IdConcepto { get; set; }
        public string Texto { get; set; } = "";
        public string OpcionCorrecta { get; set; } = "";
        public string OpcionB { get; set; } = "";
        public string OpcionC { get; set; } = "";
        public string OpcionD { get; set; } = "";
        public string? Explicacion { get; set; }
        public int Nivel { get; set; } = 1;
        public bool Activo { get; set; } = true;
    }

    public class ReporteEstudianteData
    {
        public string NombreEstudiante { get; set; } = "";
        public int? GradoEscolar { get; set; }
        public int ActividadesCompletadas { get; set; }
        public double PromedioPuntaje { get; set; }
        public int XpGanado { get; set; }
        public int RachaActual { get; set; }
        public string TopAreas { get; set; } = "";
        public string ConceptosDebiles { get; set; } = "";
        public string ConceptosDominados { get; set; } = "";
        public string ActividadPorDiaJson { get; set; } = "";
    }
}