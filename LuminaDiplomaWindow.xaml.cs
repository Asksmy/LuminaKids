using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LuminaKids
{
    public partial class LuminaDiplomaWindow : Window
    {
        public LuminaDiplomaWindow(string areaName, string areaIcon, string studentName)
        {
            InitializeComponent();
            TxtNombreArea.Text = areaName;
            TxtIconoArea.Text = areaIcon;
            TxtNombreEstudiante.Text = studentName.ToUpper();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                PrintDialog printDlg = new PrintDialog();
                // Set default orientation to landscape (horizontal)
                printDlg.PrintTicket.PageOrientation = System.Printing.PageOrientation.Landscape;

                if (printDlg.ShowDialog() == true)
                {
                    // Print target element (PrintArea is the border with NO buttons)
                    FrameworkElement printTarget = PrintArea;

                    // Save original transform and margins
                    Transform originalTransform = printTarget.LayoutTransform;
                    Thickness originalMargin = printTarget.Margin;

                    // Get printer printable page sizes
                    double printableWidth = printDlg.PrintableAreaWidth;
                    double printableHeight = printDlg.PrintableAreaHeight;

                    // Get actual size of the certificate on screen
                    double elementWidth = printTarget.ActualWidth;
                    double elementHeight = printTarget.ActualHeight;

                    if (elementWidth <= 0) elementWidth = 630; // fallback
                    if (elementHeight <= 0) elementHeight = 420; // fallback

                    // Calculate fitting scale factor (leave a 5% margin for printers)
                    double scaleX = printableWidth / elementWidth;
                    double scaleY = printableHeight / elementHeight;
                    double scale = Math.Min(scaleX, scaleY) * 0.95;

                    // Apply scale transform
                    printTarget.LayoutTransform = new ScaleTransform(scale, scale);
                    printTarget.Margin = new Thickness(0);

                    // Force measure and arrange on the element to layout it correctly inside the page size
                    Size printSize = new Size(printableWidth, printableHeight);
                    printTarget.Measure(printSize);
                    printTarget.Arrange(new Rect(
                        new Point((printableWidth - elementWidth * scale) / 2, (printableHeight - elementHeight * scale) / 2),
                        printSize
                    ));

                    // Print only the border certificate content!
                    printDlg.PrintVisual(printTarget, "Diploma de Maestria - Lumina Kids");

                    // Restore original transforms and margins
                    printTarget.LayoutTransform = originalTransform;
                    printTarget.Margin = originalMargin;

                    // Re-layout for screen presentation
                    InvalidateMeasure();

                    LuminaDialog.Success("¡Diploma impreso o guardado exitosamente!", "¡Enhorabuena!");
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"No se pudo imprimir: {ex.Message}");
            }
        }
    }
}
