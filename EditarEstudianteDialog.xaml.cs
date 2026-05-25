using System;
using System.Windows;
using System.Windows.Controls;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class EditarEstudianteDialog : Window
    {
        private readonly Usuario _estudiante;

        public EditarEstudianteDialog(Usuario estudiante)
        {
            InitializeComponent();
            _estudiante = estudiante;
            TxtNombre.Text = estudiante.Nombre;
            TxtApellido.Text = estudiante.Apellido;

            // Seleccionar condición actual
            foreach (ComboBoxItem item in CmbCondicion.Items)
                if (item.Content?.ToString() == (estudiante.Condicion ?? "Sin especificar"))
                { item.IsSelected = true; break; }

            // Seleccionar plan actual — match by partial content since DB names match exactly
            string planActual = estudiante.Plan ?? "Plan Basico (Gratis)";
            bool matched = false;
            foreach (ComboBoxItem item in CmbPlan.Items)
            {
                string? itemText = item.Content?.ToString();
                if (itemText == planActual ||
                    (itemText != null && planActual.Contains(itemText.Split(' ')[1], StringComparison.OrdinalIgnoreCase)))
                {
                    item.IsSelected = true;
                    matched = true;
                    break;
                }
            }
            if (!matched) CmbPlan.SelectedIndex = 0;

            // Seleccionar grado actual
            int gradoVal = estudiante.GradoEscolar ?? 1;
            if (gradoVal >= 1 && gradoVal <= 14)
            {
                CmbGrado.SelectedIndex = gradoVal - 1;
            }
            else
            {
                CmbGrado.SelectedIndex = 0;
            }

            // Seleccionar correo padre
            TxtCorreoPadre.Text = estudiante.CorreoPadre ?? "";

            // Estado de pago pendiente
            ChkRequierePago.IsChecked = estudiante.RequierePago;
        }

        private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            string nombre = TxtNombre.Text.Trim();
            string apellido = TxtApellido.Text.Trim();
            if (string.IsNullOrEmpty(nombre) || string.IsNullOrEmpty(apellido))
            {
                LuminaDialog.Warning("Nombre y apellido son obligatorios.", "Error");
                return;
            }

            string condicion = (CmbCondicion.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Sin especificar";
            string plan = (CmbPlan.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Plan Basico (Gratis)";
            bool requierePago = ChkRequierePago.IsChecked == true;
            int gradoEscolar = CmbGrado.SelectedIndex + 1;
            string correoPadre = TxtCorreoPadre.Text.Trim();

            // FIX 6: Validar formato de correo del padre si se proporcionó
            if (!string.IsNullOrEmpty(correoPadre))
            {
                try
                {
                    var addr = new System.Net.Mail.MailAddress(correoPadre);
                    if (addr.Address != correoPadre)
                    {
                        LuminaDialog.Warning("El correo ingresado no tiene un formato válido.\nEjemplo: nombre@correo.com", "Correo Inválido");
                        return;
                    }
                }
                catch (FormatException)
                {
                    LuminaDialog.Warning("El correo ingresado no tiene un formato válido.\nEjemplo: nombre@correo.com", "Correo Inválido");
                    return;
                }
            }

            try
            {
                await DatabaseHelper.ActualizarEstudianteAsync(_estudiante.Id, nombre, apellido, condicion, plan, requierePago, gradoEscolar, correoPadre);
                
                _estudiante.Nombre = nombre;
                _estudiante.Apellido = apellido;
                _estudiante.Condicion = condicion;
                _estudiante.Plan = plan;
                _estudiante.Pagado = !requierePago;
                _estudiante.GradoEscolar = gradoEscolar;
                _estudiante.CorreoPadre = correoPadre;

                LuminaDialog.Success($"✅ Estudiante actualizado.\nPlan: {plan}\nPago pendiente: {(requierePago ? "Sí" : "No")}", "Éxito");
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al guardar: {ex.Message}");
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e) => Close();
    }
}
