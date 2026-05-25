using System;
using System.IO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace LuminaKids.Helpers
{
    public static class CertificateGenerator
    {
        public static string GenerateCertificate(string studentName, string title)
        {
            QuestPDF.Settings.License = LicenseType.Community;
            
            string docsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string luminaFolder = Path.Combine(docsPath, "LuminaKids_Certificados");
            if (!Directory.Exists(luminaFolder))
            {
                Directory.CreateDirectory(luminaFolder);
            }
            
            string fileName = $"Certificado_{title.Replace(" ", "_")}_{DateTime.Now:yyyyMMdd_HHmmss}.pdf";
            string outputPath = Path.Combine(luminaFolder, fileName);
            
            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4.Landscape());
                    page.Margin(0);
                    page.PageColor("#FAF8F4"); // Linen/parchment background
                    
                    // Royal side accent bars
                    page.Background()
                        .Row(row =>
                        {
                            row.ConstantItem(18).Background("#4A154B"); // Deep royal purple
                            row.ConstantItem(4).Background("#DFBA6B");  // Elegant gold line
                            row.RelativeItem();
                            row.ConstantItem(4).Background("#DFBA6B");  // Elegant gold line
                            row.ConstantItem(18).Background("#4A154B"); // Deep royal purple
                        });
                    
                    page.Content()
                        .PaddingVertical(32)
                        .PaddingHorizontal(48)
                        .Column(col =>
                        {
                            col.Spacing(12);
                            
                            // Double gold border framing the inner content
                            col.Item()
                                .Border(1.5f).BorderColor("#C5A059")
                                .Padding(18)
                                .Column(inner =>
                                {
                                    inner.Spacing(14);
                                    
                                    // Academy Header Accent
                                    inner.Item().AlignCenter().Text("👑  L U M I N A   K I D S   A C A D E M Y  👑")
                                        .FontFamily("Georgia").Bold().FontSize(13).FontColor("#C5A059");
                                    
                                    // Divider Accent
                                    inner.Item().AlignCenter().Text("━━━━━━━━━━━━━ ✦ ━━━━━━━━━━━━━")
                                        .FontFamily("Arial").FontSize(9).FontColor("#DFBA6B");
                                    
                                    // Main Title
                                    inner.Item().AlignCenter().Text("CERTIFICADO DE LOGRO")
                                        .FontFamily("Georgia").Bold().FontSize(34).FontColor("#1A2B5C"); // Deep Navy
                                    
                                    // Sub-statement
                                    inner.Item().AlignCenter().Text("Este reconocimiento se otorga con honor y distinción especial a:")
                                        .FontFamily("Georgia").Italic().FontSize(14).FontColor("#555566");
                                    
                                    // Recipient Student Name
                                    inner.Item().AlignCenter().Text(studentName)
                                        .FontFamily("Georgia").Bold().FontSize(40).FontColor("#4A154B"); // Purple Name
                                    
                                    // Golden underline
                                    inner.Item().AlignCenter().Width(240).Height(1.5f).Background("#DFBA6B");
                                    
                                    // Achievement statement
                                    inner.Item().AlignCenter().Text("por haber completado con éxito todas las actividades diarias y desafíos de aprendizaje para obtener el título de:")
                                        .FontFamily("Arial").FontSize(11.5f).FontColor("#333344");
                                    
                                    // Insignia Badge Panel
                                    inner.Item().AlignCenter().Background("#F7EDF7")
                                        .Border(1f).BorderColor("#DCAAD6")
                                        .PaddingHorizontal(26).PaddingVertical(8)
                                        .Text(title)
                                        .FontFamily("Georgia").Bold().FontSize(20).FontColor("#4A154B");
                                    
                                    // Sparkle quote
                                    inner.Item().AlignCenter().Text("✨  \"¡Sigue explorando, aprendiendo y haciendo brillar tu propia luz!\"  ✨")
                                        .FontFamily("Georgia").Italic().FontSize(12).FontColor("#777788");
                                    
                                    // Footer grid for Date, Official Medal and Authorized Signature
                                    inner.Item().PaddingTop(22).Row(row =>
                                    {
                                        // Left: Issue Date
                                        row.RelativeItem().Column(c =>
                                        {
                                            c.Item().Text("Fecha de Otorgamiento").FontFamily("Arial").FontSize(9).FontColor("#777788").AlignCenter();
                                            
                                            string fechaFormateada;
                                            try
                                            {
                                                fechaFormateada = DateTime.Now.ToString("dd 'de' MMMM, yyyy", new System.Globalization.CultureInfo("es-ES"));
                                            }
                                            catch
                                            {
                                                fechaFormateada = DateTime.Now.ToString("dd/MM/yyyy");
                                            }
                                            
                                            c.Item().PaddingTop(4).Text(fechaFormateada)
                                                .FontFamily("Georgia").Bold().FontSize(11.5f).FontColor("#1A2B5C").AlignCenter();
                                            
                                            c.Item().PaddingTop(2).Width(120).Height(1).Background("#D1D1D6").AlignCenter();
                                        });
                                        
                                        // Center: Official Medal
                                        row.ConstantItem(120).Column(c =>
                                        {
                                            c.Item().AlignCenter().Text("🏅").FontSize(32);
                                            c.Item().AlignCenter().Text("SELLO OFICIAL").FontFamily("Georgia").Bold().FontSize(8).FontColor("#C5A059");
                                            c.Item().AlignCenter().Text("EXCELENCIA").FontFamily("Arial").FontSize(6).FontColor("#777788");
                                        });
                                        
                                        // Right: Director Signature
                                        row.RelativeItem().Column(c =>
                                        {
                                            c.Item().Text("Director de Academia").FontFamily("Arial").FontSize(9).FontColor("#777788").AlignCenter();
                                            
                                            c.Item().PaddingTop(4).Text("Lumina Kids Académico")
                                                .FontFamily("Georgia").Italic().Bold().FontSize(11.5f).FontColor("#4A154B").AlignCenter();
                                            
                                            c.Item().PaddingTop(2).Width(120).Height(1).Background("#D1D1D6").AlignCenter();
                                        });
                                    });
                                });
                        });
                });
            })
            .GeneratePdf(outputPath);
            
            return outputPath;
        }
    }
}
