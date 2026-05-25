using System;
using System.IO;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using LuminaKids.Models;

namespace LuminaKids.Helpers
{
    public static class InvoiceGenerator
    {
        public static string GenerateInvoice(Usuario usuario)
        {
            // Inicializar la licencia de QuestPDF
            QuestPDF.Settings.License = LicenseType.Community;

            string docsPath = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string luminaFolder = Path.Combine(docsPath, "LuminaKids_Facturas");
            if (!Directory.Exists(luminaFolder))
            {
                Directory.CreateDirectory(luminaFolder);
            }

            string invoiceNumber = $"LK-{DateTime.Now:yyyyMMdd}-{usuario.Id:D4}";
            string fileName = $"Factura_{invoiceNumber}.pdf";
            string outputPath = Path.Combine(luminaFolder, fileName);

            decimal subtotal = usuario.PrecioPlan;
            decimal itbis = subtotal * 0.18m;
            decimal total = subtotal + itbis;
            
            string statusText = usuario.Pagado ? "PAGADO" : "PENDIENTE";
            string statusColor = usuario.Pagado ? "#27AE60" : "#E74C3C";
            string statusBg = usuario.Pagado ? "#E8F5E9" : "#FDEDEC";

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(1.5f, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(11).FontFamily(Fonts.Arial));

                    // ================= HEADER =================
                    page.Header().Row(row =>
                    {
                        row.RelativeItem().Column(col =>
                        {
                            col.Item().Text("LUMINA KIDS")
                               .SemiBold().FontSize(28).FontColor("#8E44AD");
                            col.Item().Text("Educación Inclusiva y Adaptativa")
                               .FontSize(11).FontColor(Colors.Grey.Darken1).Italic();
                        });

                        row.ConstantItem(180).Column(col =>
                        {
                            col.Item().Text("FACTURA").FontSize(22).Bold().AlignRight().FontColor("#2C3E50");
                            col.Item().Text($"No. Documento: {invoiceNumber}").FontSize(10).Bold().AlignRight().FontColor(Colors.Grey.Darken3);
                            col.Item().Text($"Fecha de Emisión: {DateTime.Now:dd/MM/yyyy}").FontSize(9).AlignRight().FontColor(Colors.Grey.Darken2);
                        });
                    });

                    // ================= CONTENT =================
                    page.Content().PaddingVertical(1.2f, Unit.Centimetre).Column(col =>
                    {
                        col.Spacing(24);

                        // SECCIÓN DE DATOS (Cliente y Estado)
                        col.Item().Row(row =>
                        {
                            // Datos Estudiante
                            row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Background(Colors.Grey.Lighten4).Padding(14).Column(colUser =>
                            {
                                colUser.Item().Text("FACTURADO A:").FontSize(9).Bold().FontColor(Colors.Grey.Darken2);
                                colUser.Item().PaddingTop(4).Text(usuario.NombreCompleto).FontSize(14).Bold().FontColor("#2C3E50");
                                colUser.Item().PaddingTop(2).Text($"Usuario: @{usuario.NombreUsuario}").FontSize(10).FontColor(Colors.Grey.Darken3);
                                colUser.Item().Text($"Condición: {usuario.Condicion ?? "No especificada"}").FontSize(10).FontColor(Colors.Grey.Darken3);
                            });

                            row.ConstantItem(24);

                            // Información de Pago
                            row.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Background(Colors.Grey.Lighten4).Padding(14).Column(colMeta =>
                            {
                                colMeta.Item().Text("ESTADO DE LA FACTURA:").FontSize(9).Bold().FontColor(Colors.Grey.Darken2);
                                
                                // Badge del Estado de Pago
                                colMeta.Item().PaddingTop(6).Border(1).BorderColor(statusColor).Background(statusBg).Padding(6).AlignCenter().Text(statusText).FontSize(13).Bold().FontColor(statusColor);
                                
                                colMeta.Item().PaddingTop(10).Text($"Plan Contratado: {usuario.Plan ?? "Sin Plan"}").FontSize(10).FontColor(Colors.Grey.Darken3);
                            });
                        });

                        // TABLA DE DETALLES
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.RelativeColumn();
                                columns.ConstantColumn(140);
                            });

                            // Encabezado de la Tabla
                            table.Header(header =>
                            {
                                header.Cell().Background("#2C3E50").Padding(10).Text("Concepto / Descripción").FontColor(Colors.White).Bold().FontSize(11);
                                header.Cell().Background("#2C3E50").Padding(10).AlignRight().Text("Subtotal (RD$)").FontColor(Colors.White).Bold().FontSize(11);
                            });

                            // Fila 1: Suscripción
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(10).Text($"Suscripción Plan Lumina Kids - {usuario.Plan ?? "Básico"}");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(10).AlignRight().Text($"RD$ {subtotal:N2}");

                            // Fila 2: ITBIS
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(10).Text("ITBIS (18%)");
                            table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten3).Padding(10).AlignRight().Text($"RD$ {itbis:N2}");

                            // Totales
                            table.Cell().Padding(10).AlignRight().Text("TOTAL FACTURADO:").Bold().FontSize(12).FontColor("#2C3E50");
                            table.Cell().Background("#8E44AD").Padding(10).AlignRight().Text($"RD$ {total:N2}").FontColor(Colors.White).Bold().FontSize(12);
                        });

                        // Mensajes Adicionales
                        col.Item().PaddingTop(30).Column(msgCol =>
                        {
                            msgCol.Spacing(6);
                            msgCol.Item().Text("Términos y Condiciones de Pago:").FontSize(9).Bold().FontColor(Colors.Grey.Darken3);
                            msgCol.Item().Text("1. Esta factura es un comprobante digital oficial emitido por Lumina Kids.").FontSize(8).FontColor(Colors.Grey.Darken2);
                            msgCol.Item().Text("2. Los planes de suscripción brindan acceso ilimitado a todas las herramientas adaptativas y juegos premium correspondientes a la categoría del plan.").FontSize(8).FontColor(Colors.Grey.Darken2);
                            msgCol.Item().Text("3. Para consultas relacionadas con facturación, por favor contactar al departamento administrativo.").FontSize(8).FontColor(Colors.Grey.Darken2);
                        });
                    });

                    // ================= FOOTER =================
                    page.Footer().Column(footerCol =>
                    {
                        footerCol.Item().LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
                        footerCol.Item().PaddingTop(10).Row(row =>
                        {
                            row.RelativeItem().Text("Lumina Kids — Tecnología Educativa Inclusiva").FontSize(8).FontColor(Colors.Grey.Darken1);
                            row.RelativeItem().AlignRight().Text("soporte@luminakids.edu  |  www.luminakids.edu").FontSize(8).FontColor(Colors.Grey.Darken1);
                        });
                    });
                });
            })
            .GeneratePdf(outputPath);

            return outputPath;
        }
    }
}
