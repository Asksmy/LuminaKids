using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using LuminaKids.Models;
using LuminaKids.Data;

namespace LuminaKids
{
    public partial class GestionarPagoDialog : Window
    {
        private readonly Usuario _usuario;
        private string _selectedMethod = "Tarjeta"; // Default

        public GestionarPagoDialog(Usuario usuario)
        {
            InitializeComponent();
            _usuario = usuario;
            CargarDetallesPlan();
            SeleccionarMetodoPago("Tarjeta");
        }

        private void CargarDetallesPlan()
        {
            string plan = _usuario.Plan ?? "Plan Premium (RD$1,200)";
            decimal precio = _usuario.PrecioPlan > 0 ? _usuario.PrecioPlan : 1200;

            TxtNombrePlan.Text = $"{plan}";
            TxtPlanPrecioTag.Text = $"RD$ {precio:N0}";
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
            {
                DragMove();
            }
        }

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnPayMethod_Click(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border && border.Tag is string method)
            {
                SeleccionarMetodoPago(method);
            }
        }

        private void SeleccionarMetodoPago(string method)
        {
            _selectedMethod = method;

            // Reset borders
            BtnPayTarjeta.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#352D75"));
            BtnPayTarjeta.BorderThickness = new Thickness(1.5);
            BtnPayPaypal.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#352D75"));
            BtnPayPaypal.BorderThickness = new Thickness(1.5);
            BtnPayTransfer.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#352D75"));
            BtnPayTransfer.BorderThickness = new Thickness(1.5);

            // Hide all forms
            FormTarjeta.Visibility = Visibility.Collapsed;
            FormPaypal.Visibility = Visibility.Collapsed;
            FormTransfer.Visibility = Visibility.Collapsed;

            // Highlight active & show form
            if (method == "Tarjeta")
            {
                BtnPayTarjeta.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6366F1"));
                BtnPayTarjeta.BorderThickness = new Thickness(2);
                FormTarjeta.Visibility = Visibility.Visible;
            }
            else if (method == "Paypal")
            {
                BtnPayPaypal.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6366F1"));
                BtnPayPaypal.BorderThickness = new Thickness(2);
                FormPaypal.Visibility = Visibility.Visible;
            }
            else if (method == "Transfer")
            {
                BtnPayTransfer.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6366F1"));
                BtnPayTransfer.BorderThickness = new Thickness(2);
                FormTransfer.Visibility = Visibility.Visible;
            }
        }

        private async void BtnConfirmar_Click(object sender, RoutedEventArgs e)
        {
            // Validaciones
            if (_selectedMethod == "Tarjeta")
            {
                if (string.IsNullOrWhiteSpace(TxtCardName.Text) || TxtCardName.Text.Length < 3)
                {
                    LuminaDialog.Info("Por favor, ingresa el nombre completo del titular de la tarjeta.", "Campo Requerido");
                    return;
                }
                if (string.IsNullOrWhiteSpace(TxtCardNumber.Text) || TxtCardNumber.Text.Length < 15)
                {
                    LuminaDialog.Info("Por favor, ingresa un número de tarjeta de crédito válido (15 o 16 dígitos).", "Tarjeta Inválida");
                    return;
                }
                if (string.IsNullOrWhiteSpace(TxtCardExpiry.Text) || !TxtCardExpiry.Text.Contains("/"))
                {
                    LuminaDialog.Info("Por favor, ingresa la fecha de expiración en formato MM/AA.", "Expiración Requerida");
                    return;
                }
                if (string.IsNullOrWhiteSpace(TxtCardCvv.Text) || TxtCardCvv.Text.Length < 3)
                {
                    LuminaDialog.Info("Por favor, ingresa el código CVV (3 o 4 dígitos de seguridad en la parte trasera).", "CVV Requerido");
                    return;
                }
            }
            else if (_selectedMethod == "Paypal")
            {
                if (string.IsNullOrWhiteSpace(TxtPaypalEmail.Text) || !TxtPaypalEmail.Text.Contains("@") || !TxtPaypalEmail.Text.Contains("."))
                {
                    LuminaDialog.Info("Por favor, ingresa un correo electrónico de PayPal válido.", "PayPal Requerido");
                    return;
                }
            }
            else if (_selectedMethod == "Transfer")
            {
                if (string.IsNullOrWhiteSpace(TxtTransferBank.Text))
                {
                    LuminaDialog.Info("Por favor, especifica el Banco de Origen desde donde realizaste la transferencia.", "Banco Requerido");
                    return;
                }
                if (string.IsNullOrWhiteSpace(TxtTransferRef.Text))
                {
                    LuminaDialog.Info("Por favor, ingresa el Número de Referencia o comprobante bancario.", "Referencia Requerida");
                    return;
                }
            }

            // Iniciar Simulación de Pago
            TxtProgressStatus.Visibility = Visibility.Visible;
            PrgProgress.Visibility = Visibility.Visible;
            BtnConfirmar.IsEnabled = false;
            BtnPayTarjeta.IsEnabled = false;
            BtnPayPaypal.IsEnabled = false;
            BtnPayTransfer.IsEnabled = false;

            string plan = _usuario.Plan ?? "Plan Premium (RD$1,200)";
            string infoMethod = _selectedMethod == "Tarjeta" ? "Tarjeta de Crédito" : (_selectedMethod == "Paypal" ? "PayPal" : "Transacción Bancaria");

            try
            {
                if (_selectedMethod == "Tarjeta" || _selectedMethod == "Paypal")
                {
                    TxtProgressStatus.Text = "Conectando con el servidor de pagos seguro...";
                    await Task.Delay(1200);
                    TxtProgressStatus.Text = "Autorizando la transacción...";
                    await Task.Delay(1000);
                    TxtProgressStatus.Text = "Confirmando acreditación bancaria...";
                    await Task.Delay(800);

                    // PAGO EXITOSO - ACTIVACIÓN AUTOMÁTICA
                    await DatabaseHelper.MarcarPagadoAsync(_usuario.Id, true);
                    _usuario.Pagado = true; // Actualizar sesión local

                    // Notificar al admin
                    string obsMsg = $"El estudiante {_usuario.NombreCompleto} completó el pago de su plan '{plan}' automáticamente usando {infoMethod}. El plan se activó automáticamente.";
                    await DatabaseHelper.AgregarObservacionAsync(_usuario.Id, _usuario.Id, obsMsg, "Solicitud de Plan");

                    LuminaDialog.Success("✅ ¡Pago Completado con Éxito!\n\nTu suscripción ha sido activada automáticamente. Disfruta de todos tus beneficios y minijuegos premium ahora mismo.", "¡Aventura Desbloqueada!");
                    DialogResult = true;
                    Close();
                }
                else // Transferencia
                {
                    TxtProgressStatus.Text = "Registrando solicitud de verificación de transferencia...";
                    await Task.Delay(1500);

                    // Notificar al admin
                    string obsMsg = $"El estudiante {_usuario.NombreCompleto} reportó una Transacción Bancaria para pagar su plan '{plan}'. Banco de origen: {TxtTransferBank.Text}, Ref: {TxtTransferRef.Text}. Verificación pendiente.";
                    await DatabaseHelper.AgregarObservacionAsync(_usuario.Id, _usuario.Id, obsMsg, "Solicitud de Plan");

                    LuminaDialog.Success("🏦 ¡Transferencia Registrada!\n\nHemos enviado la información al administrador. Una vez verificada la transacción, se activará tu suscripción premium. ¡Muchas gracias!", "Registro Exitoso");
                    DialogResult = true;
                    Close();
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Hubo un error al procesar el pago: {ex.Message}");
                TxtProgressStatus.Visibility = Visibility.Collapsed;
                PrgProgress.Visibility = Visibility.Collapsed;
                BtnConfirmar.IsEnabled = true;
                BtnPayTarjeta.IsEnabled = true;
                BtnPayPaypal.IsEnabled = true;
                BtnPayTransfer.IsEnabled = true;
            }
        }
    }
}
