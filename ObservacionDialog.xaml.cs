using System;
using System.Windows;
using System.Windows.Controls;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class ObservacionDialog : Window
    {
        private readonly Usuario _estudiante;
        private readonly Usuario _admin;

        public ObservacionDialog(Usuario estudiante, Usuario admin)
        {
            InitializeComponent();
            _estudiante = estudiante;
            _admin = admin;
            TxtEstudiante.Text = $"Para: {_estudiante.NombreCompleto} (@{_estudiante.NombreUsuario})";
        }

        private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            string observacion = TxtObservacion.Text.Trim();
            if (string.IsNullOrEmpty(observacion))
            {
                LuminaDialog.Warning("Por favor escribe una observación.", "Validación");
                return;
            }

            string? categoria = (CmbCategoria.SelectedItem as ComboBoxItem)?.Content?.ToString();

            try
            {
                await DatabaseHelper.AgregarObservacionAsync(_estudiante.Id, _admin.Id, observacion, categoria);
                LuminaDialog.Success("✅ Observación guardada correctamente.", "Éxito");
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error: {ex.Message}");
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}