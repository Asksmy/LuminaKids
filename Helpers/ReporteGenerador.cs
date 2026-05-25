using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids.Helpers
{
    public static class ReporteGenerador
    {
        public static async Task<string?> GenerarYAbrirReporteAsync(int idUsuario, string nombreEstudiante)
        {
            try
            {
                var datos = await DatabaseHelper.GetDatosReporteAsync(idUsuario);
                if (datos == null) return null;

                string html = GenerarHtml(datos);

                string carpeta = Path.Combine(Path.GetTempPath(), "LuminaKids_Reportes");
                Directory.CreateDirectory(carpeta);
                string nombreArchivo = $"Reporte_{nombreEstudiante.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd_HHmmss}.html";
                string ruta = Path.Combine(carpeta, nombreArchivo);

                await File.WriteAllTextAsync(ruta, html);

                var psi = new ProcessStartInfo { FileName = ruta, UseShellExecute = true };
                Process.Start(psi);

                return ruta;
            }
            catch
            {
                return null;
            }
        }

        private static string GenerarHtml(ReporteEstudianteData d)
        {
            string gradoTexto = d.GradoEscolar switch
            {
                1 => "Pre-K",
                2 => "Kinder",
                int n when n >= 3 && n <= 14 => $"{n - 2}° Grado",
                _ => "No especificado"
            };

            string fechaReporte = DateTime.Now.ToString("dd 'de' MMMM, yyyy");

            // Parse daily activity JSON for mini chart
            string actividadChart = GenerarGraficoSemanal(d.ActividadPorDiaJson);

            // Calculate stars (1-5) based on avg score
            int estrellas = d.PromedioPuntaje >= 90 ? 5 :
                            d.PromedioPuntaje >= 75 ? 4 :
                            d.PromedioPuntaje >= 60 ? 3 :
                            d.PromedioPuntaje >= 40 ? 2 : 1;
            string estrellasHtml = new string('⭐', estrellas) + new string('☆', 5 - estrellas);

            return $@"<!DOCTYPE html>
<html lang='es'>
<head>
<meta charset='UTF-8'>
<meta name='viewport' content='width=device-width, initial-scale=1.0'>
<title>Reporte Semanal - {EscapeHtml(d.NombreEstudiante)} | Lumina Kids</title>
<style>
  @import url('https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700;800&display=swap');
  :root {{
    --primary: #7C3AED;
    --primary-light: #A78BFA;
    --primary-bg: #F5F3FF;
    --success: #10B981;
    --warning: #F59E0B;
    --danger: #EF4444;
    --text: #1F2937;
    --text-light: #6B7280;
    --border: #E5E7EB;
    --card-shadow: 0 4px 6px -1px rgba(0,0,0,.1), 0 2px 4px -2px rgba(0,0,0,.1);
  }}
  * {{ margin:0; padding:0; box-sizing:border-box; }}
  body {{
    font-family: 'Inter', -apple-system, BlinkMacSystemFont, sans-serif;
    background: linear-gradient(135deg, #F5F3FF 0%, #EDE9FE 50%, #F0F9FF 100%);
    color: var(--text);
    min-height: 100vh;
    padding: 32px 16px;
  }}
  .container {{ max-width: 700px; margin: 0 auto; }}
  
  /* Header */
  .header {{
    background: linear-gradient(135deg, #7C3AED, #A855F7, #C084FC);
    border-radius: 20px;
    padding: 32px;
    color: white;
    text-align: center;
    box-shadow: 0 20px 60px rgba(124,58,237,0.3);
    margin-bottom: 24px;
  }}
  .header .logo {{ font-size: 42px; margin-bottom: 8px; }}
  .header h1 {{ font-size: 28px; font-weight: 800; margin-bottom: 4px; }}
  .header .subtitle {{ font-size: 15px; opacity: 0.85; }}
  .header .fecha {{ font-size: 13px; opacity: 0.7; margin-top: 12px; }}

  /* Cards */
  .card {{
    background: white;
    border-radius: 16px;
    padding: 24px;
    margin-bottom: 20px;
    box-shadow: var(--card-shadow);
    border: 1px solid var(--border);
  }}
  .card-title {{
    font-size: 16px;
    font-weight: 700;
    color: var(--primary);
    margin-bottom: 16px;
    display: flex;
    align-items: center;
    gap: 8px;
  }}

  /* Stats grid */
  .stats {{ display: grid; grid-template-columns: repeat(2, 1fr); gap: 14px; }}
  .stat-box {{
    background: var(--primary-bg);
    border-radius: 14px;
    padding: 18px;
    text-align: center;
  }}
  .stat-value {{ font-size: 32px; font-weight: 800; color: var(--primary); }}
  .stat-label {{ font-size: 12px; color: var(--text-light); margin-top: 4px; font-weight: 500; }}

  /* Progress bar */
  .progress-wrap {{ margin: 12px 0; }}
  .progress-label {{ display: flex; justify-content: space-between; font-size: 13px; margin-bottom: 6px; }}
  .progress-bar {{ height: 10px; background: #E5E7EB; border-radius: 5px; overflow: hidden; }}
  .progress-fill {{ height: 100%; border-radius: 5px; transition: width 0.5s; }}
  .fill-green {{ background: linear-gradient(90deg, #10B981, #34D399); }}
  .fill-purple {{ background: linear-gradient(90deg, #7C3AED, #A855F7); }}
  .fill-amber {{ background: linear-gradient(90deg, #F59E0B, #FBBF24); }}
  .fill-red {{ background: linear-gradient(90deg, #EF4444, #F87171); }}

  /* Areas */
  .area-item {{
    display: flex;
    align-items: center;
    padding: 12px 14px;
    border-radius: 12px;
    margin-bottom: 8px;
    background: #FAFAFA;
    border: 1px solid #F3F4F6;
  }}
  .area-emoji {{ font-size: 24px; margin-right: 12px; }}
  .area-name {{ font-weight: 600; font-size: 14px; flex:1; }}
  .area-badge {{
    padding: 4px 12px;
    border-radius: 20px;
    font-size: 12px;
    font-weight: 600;
  }}
  .badge-strong {{ background: #D1FAE5; color: #065F46; }}
  .badge-weak {{ background: #FEE2E2; color: #991B1B; }}

  /* Chart */
  .chart {{ display: flex; align-items: flex-end; gap: 8px; height: 100px; padding: 10px 0; }}
  .chart-bar {{
    flex: 1;
    background: linear-gradient(180deg, var(--primary), var(--primary-light));
    border-radius: 6px 6px 0 0;
    min-height: 4px;
    position: relative;
  }}
  .chart-bar .bar-val {{
    position: absolute;
    top: -20px;
    left: 50%;
    transform: translateX(-50%);
    font-size: 11px;
    font-weight: 700;
    color: var(--primary);
  }}
  .chart-labels {{ display: flex; gap: 8px; }}
  .chart-labels span {{ flex:1; text-align:center; font-size:11px; color:var(--text-light); font-weight:500; }}

  /* Stars */
  .stars {{ font-size: 28px; letter-spacing: 4px; text-align: center; margin: 10px 0; }}

  /* Tips */
  .tip {{
    background: linear-gradient(135deg, #FFF7ED, #FFFBEB);
    border: 1px solid #FDE68A;
    border-radius: 12px;
    padding: 16px 18px;
    font-size: 14px;
    line-height: 1.6;
    color: #92400E;
  }}
  .tip strong {{ color: #B45309; }}

  /* Footer */
  .footer {{
    text-align: center;
    padding: 24px;
    font-size: 13px;
    color: var(--text-light);
  }}
  .footer a {{ color: var(--primary); text-decoration: none; font-weight: 600; }}

  @media print {{
    body {{ background: white; padding: 0; }}
    .header {{ box-shadow: none; }}
    .card {{ box-shadow: none; break-inside: avoid; }}
  }}
</style>
</head>
<body>
<div class='container'>
  <!-- Header -->
  <div class='header'>
    <div class='logo'>🌟</div>
    <h1>Reporte Semanal</h1>
    <div class='subtitle'>{EscapeHtml(d.NombreEstudiante)} — {gradoTexto}</div>
    <div class='fecha'>📅 {fechaReporte}</div>
  </div>

  <!-- Resumen General -->
  <div class='card'>
    <div class='card-title'>📊 Resumen General</div>
    <div class='stats'>
      <div class='stat-box'>
        <div class='stat-value'>{d.ActividadesCompletadas}</div>
        <div class='stat-label'>Actividades Completadas</div>
      </div>
      <div class='stat-box'>
        <div class='stat-value'>{d.XpGanado}</div>
        <div class='stat-label'>XP Ganado</div>
      </div>
      <div class='stat-box'>
        <div class='stat-value'>🔥 {d.RachaActual}</div>
        <div class='stat-label'>Racha de Días</div>
      </div>
      <div class='stat-box'>
        <div class='stat-value'>{d.PromedioPuntaje:F0}%</div>
        <div class='stat-label'>Puntaje Promedio</div>
      </div>
    </div>
  </div>

  <!-- Calificación -->
  <div class='card'>
    <div class='card-title'>⭐ Rendimiento Global</div>
    <div class='stars'>{estrellasHtml}</div>
    <div class='progress-wrap'>
      <div class='progress-label'>
        <span>Puntaje promedio</span>
        <span style='font-weight:700; color:var(--primary);'>{d.PromedioPuntaje:F0}%</span>
      </div>
      <div class='progress-bar'>
        <div class='progress-fill {(d.PromedioPuntaje >= 70 ? "fill-green" : d.PromedioPuntaje >= 40 ? "fill-amber" : "fill-red")}' style='width:{Math.Min(d.PromedioPuntaje, 100):F0}%'></div>
      </div>
    </div>
  </div>

  <!-- Áreas fuertes y débiles -->
  <div class='card'>
    <div class='card-title'>🎯 Áreas de Aprendizaje</div>
    {GenerarAreasHtml(d.ConceptosDominados, true)}
    {GenerarAreasHtml(d.ConceptosDebiles, false)}
    {(string.IsNullOrEmpty(d.ConceptosDominados) && string.IsNullOrEmpty(d.ConceptosDebiles) 
        ? "<p style='color:#999;font-size:14px;text-align:center;padding:12px;'>Aún no hay suficientes datos. ¡Sigue practicando!</p>" 
        : "")}
  </div>

  <!-- Actividad por día -->
  <div class='card'>
    <div class='card-title'>📈 Actividad de la Semana</div>
    {actividadChart}
  </div>

  <!-- Recomendaciones -->
  <div class='card'>
    <div class='card-title'>💡 Recomendaciones</div>
    <div class='tip'>
      <strong>Para esta semana:</strong><br>
      {GenerarRecomendacion(d)}
    </div>
  </div>

  <!-- Footer -->
  <div class='footer'>
    Generado automáticamente por <a href='#'>Lumina Kids</a> ✨<br>
    Este reporte es confidencial y está destinado al padre/tutor del estudiante.
  </div>
</div>
</body>
</html>";
        }

        private static string GenerarAreasHtml(string areas, bool esFuerte)
        {
            if (string.IsNullOrWhiteSpace(areas)) return "";

            var items = areas.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var sb = new System.Text.StringBuilder();
            foreach (var item in items)
            {
                string emoji = item.ToLower() switch
                {
                    var s when s.Contains("matem") => "📐",
                    var s when s.Contains("lectu") || s.Contains("gram") || s.Contains("vocab") => "📖",
                    var s when s.Contains("cienc") || s.Contains("solar") || s.Contains("cuerpo") => "🔬",
                    var s when s.Contains("creat") || s.Contains("patron") || s.Contains("color") => "🎨",
                    var s when s.Contains("socio") || s.Contains("emoci") || s.Contains("empat") => "💝",
                    _ => "📚"
                };
                string badgeClass = esFuerte ? "badge-strong" : "badge-weak";
                string badgeText = esFuerte ? "✓ Domina" : "↑ Reforzar";

                sb.AppendLine($@"<div class='area-item'>
  <span class='area-emoji'>{emoji}</span>
  <span class='area-name'>{EscapeHtml(item)}</span>
  <span class='area-badge {badgeClass}'>{badgeText}</span>
</div>");
            }
            return sb.ToString();
        }

        private static string GenerarGraficoSemanal(string json)
        {
            // json is expected as: [{"dia":"Lun","n":3},{"dia":"Mar","n":1},...] or empty
            if (string.IsNullOrWhiteSpace(json) || json == "[]")
            {
                return "<p style='color:#999;font-size:14px;text-align:center;padding:20px;'>No hay datos de actividad esta semana.</p>";
            }

            try
            {
                var dias = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(json);
                if (dias.ValueKind != System.Text.Json.JsonValueKind.Array) return "";

                int maxVal = 1;
                var entries = new System.Collections.Generic.List<(string dia, int n)>();
                foreach (var el in dias.EnumerateArray())
                {
                    string dia = el.GetProperty("dia").GetString() ?? "";
                    int n = el.GetProperty("n").GetInt32();
                    entries.Add((dia, n));
                    if (n > maxVal) maxVal = n;
                }

                var bars = new System.Text.StringBuilder();
                bars.Append("<div class='chart'>");
                foreach (var (dia, n) in entries)
                {
                    double pct = (double)n / maxVal * 100;
                    bars.Append($"<div class='chart-bar' style='height:{Math.Max(pct, 5):F0}%'><span class='bar-val'>{n}</span></div>");
                }
                bars.Append("</div><div class='chart-labels'>");
                foreach (var (dia, _) in entries)
                {
                    bars.Append($"<span>{EscapeHtml(dia)}</span>");
                }
                bars.Append("</div>");
                return bars.ToString();
            }
            catch
            {
                return "<p style='color:#999;font-size:14px;text-align:center;'>Datos no disponibles.</p>";
            }
        }

        private static string GenerarRecomendacion(ReporteEstudianteData d)
        {
            var tips = new System.Collections.Generic.List<string>();

            if (d.RachaActual >= 7)
                tips.Add("¡Excelente racha! Mantén el ritmo de práctica diaria. 🔥");
            else if (d.RachaActual >= 3)
                tips.Add("Buena racha de {0} días. ¡Intenta llegar a 7 para desbloquear recompensas!");
            else
                tips.Add("Practica un poco cada día para crear un hábito de estudio. ¡Cada día cuenta! 📅");

            if (!string.IsNullOrEmpty(d.ConceptosDebiles))
                tips.Add($"Enfocarse en las áreas a reforzar: <strong>{EscapeHtml(d.ConceptosDebiles)}</strong>.");

            if (d.PromedioPuntaje >= 85)
                tips.Add("El desempeño es excelente. Considere actividades de nivel más avanzado. 🚀");
            else if (d.PromedioPuntaje < 50)
                tips.Add("Recomendamos sesiones cortas de 10-15 minutos para mejorar la concentración.");

            tips.Add("Revise juntos las actividades completadas y celebre los logros, por pequeños que sean. 🎉");

            return string.Join("<br><br>", tips).Replace("{0}", d.RachaActual.ToString());
        }

        private static string EscapeHtml(string s)
        {
            return s?.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;") ?? "";
        }

        /// <summary>
        /// Envía el reporte HTML generado al correo del padre/tutor de forma asíncrona.
        /// </summary>
        public static async Task<bool> EnviarReportePorCorreoAsync(string htmlContent, string destinatario, string nombreEstudiante)
        {
            if (string.IsNullOrWhiteSpace(destinatario)) return false;

            try
            {
                using (var mail = new System.Net.Mail.MailMessage())
                {
                    mail.From = new System.Net.Mail.MailAddress(AppConfig.SmtpUser, "Lumina Kids");
                    mail.To.Add(destinatario);
                    mail.Subject = $"Reporte de Progreso Educativo: {nombreEstudiante}";
                    mail.Body = htmlContent;
                    mail.IsBodyHtml = true;

                    using (var smtp = new System.Net.Mail.SmtpClient(AppConfig.SmtpHost, AppConfig.SmtpPort))
                    {
                        smtp.Credentials = new System.Net.NetworkCredential(AppConfig.SmtpUser, AppConfig.SmtpPass);
                        smtp.EnableSsl = true;
                        await smtp.SendMailAsync(mail);
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al enviar correo: {ex.Message}");
                return false;
            }
        }
    }
}
