using System;
using System.Windows;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class EnviarRegaloDialog : Window
    {
        private readonly Usuario _estudiante;

        public EnviarRegaloDialog(Usuario estudiante)
        {
            InitializeComponent();
            _estudiante = estudiante;
            TxtDestinatario.Text = $"Para: {estudiante.NombreCompleto}";
        }

        private async void BtnEnviar_Click(object sender, RoutedEventArgs e)
        {
            string mensaje = TxtMensaje.Text.Trim();
            if (string.IsNullOrEmpty(mensaje))
            {
                LuminaDialog.Warning("Escribe un mensaje de reconocimiento.", "Error");
                return;
            }

            if (!int.TryParse(TxtPuntos.Text.Trim(), out int puntos) || puntos < 0)
            {
                LuminaDialog.Warning("Ingresa una cantidad válida de puntos.", "Error");
                return;
            }

            try
            {
                if (_estudiante.Id == 0)
                {
                    await DatabaseHelper.EnviarNotificacionMasivaAsync(mensaje, puntos);
                    LuminaDialog.Success($"✅ Regalo Global de {puntos}⭐ enviado a TODOS los estudiantes.", "Éxito");
                }
                else
                {
                    await DatabaseHelper.EnviarNotificacionAdminAsync(_estudiante.Id, mensaje, puntos);
                    LuminaDialog.Success($"✅ Regalo de {puntos}⭐ enviado a {_estudiante.Nombre}.", "Éxito");
                }
                Close();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al enviar regalo: {ex.Message}");
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
