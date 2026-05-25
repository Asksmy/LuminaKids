using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    /// <summary>
    /// Dialog para crear o editar una Actividad del catálogo.
    /// Si _idActividad == null, está en modo "crear nuevo".
    /// </summary>
    public partial class EditarActividadDialog : Window
    {
        private readonly int? _idActividad;
        private List<TipoActividadVM> _tipos = new();
        private List<AreaVM> _areas = new();
        private List<NivelVM> _niveles = new();

        public bool GuardadoExitoso { get; private set; }

        public EditarActividadDialog() : this(null) { }

        public EditarActividadDialog(int? idActividad)
        {
            InitializeComponent();
            _idActividad = idActividad;
            TxtTitulo.Text = _idActividad.HasValue ? "✏️ Editar Actividad" : "✨ Nueva Actividad";
            CargarCatalogosAsync();
        }

        private async void CargarCatalogosAsync()
        {
            try
            {
                // Catálogos auxiliares
                _tipos = await DatabaseHelper.GetTiposActividadAsync();
                _areas = await DatabaseHelper.GetAreasParaCatalogoAsync();
                _niveles = await DatabaseHelper.GetNivelesDificultadAsync();

                CmbTipo.ItemsSource = _tipos;
                CmbTipo.DisplayMemberPath = "Nombre";
                CmbArea.ItemsSource = _areas;
                CmbArea.DisplayMemberPath = "Nombre";
                CmbNivel.ItemsSource = _niveles;
                CmbNivel.DisplayMemberPath = "Nombre";

                // Si es edición, cargar la fila existente
                if (_idActividad.HasValue)
                {
                    var det = await DatabaseHelper.GetActividadDetalleAsync(_idActividad.Value);
                    if (det != null)
                    {
                        TxtNombre.Text = det.Nombre;
                        TxtDescripcion.Text = det.Descripcion ?? "";
                        TxtIcono.Text = det.Icono ?? "";
                        TxtPuntos.Text = det.PuntosBase.ToString();
                        TxtXp.Text = det.XpBase.ToString();
                        TxtTiempo.Text = det.TiempoSegundos?.ToString() ?? "";
                        ChkActivo.IsChecked = det.Activo;

                        CmbTipo.SelectedItem = _tipos.FirstOrDefault(t => t.Id == det.IdTipo);
                        CmbArea.SelectedItem = _areas.FirstOrDefault(a => a.Id == det.IdArea);
                        CmbNivel.SelectedItem = _niveles.FirstOrDefault(n => n.Id == det.IdNivel);
                    }
                }
                else
                {
                    // Defaults razonables
                    CmbTipo.SelectedIndex = 0;
                    CmbArea.SelectedIndex = 0;
                    CmbNivel.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                MostrarError("Error cargando catálogos: " + ex.Message);
            }
        }

        private async void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // Validación: campos requeridos
            string nombre = TxtNombre.Text.Trim();
            if (string.IsNullOrEmpty(nombre)) { MostrarError("El nombre es requerido."); return; }
            if (CmbTipo.SelectedItem is not TipoActividadVM tipo) { MostrarError("Elige un tipo."); return; }
            if (CmbArea.SelectedItem is not AreaVM area) { MostrarError("Elige un área."); return; }
            if (CmbNivel.SelectedItem is not NivelVM nivel) { MostrarError("Elige una dificultad."); return; }

            if (!int.TryParse(TxtPuntos.Text, out int puntos) || puntos < 0) { MostrarError("Puntos debe ser un número ≥ 0."); return; }
            if (!int.TryParse(TxtXp.Text, out int xp) || xp < 0) { MostrarError("XP debe ser un número ≥ 0."); return; }

            int? tiempo = null;
            if (!string.IsNullOrWhiteSpace(TxtTiempo.Text))
            {
                if (!int.TryParse(TxtTiempo.Text, out int t) || t <= 0)
                {
                    MostrarError("Tiempo debe ser un número positivo o dejarse vacío."); return;
                }
                tiempo = t;
            }

            BtnGuardar.IsEnabled = false;
            try
            {
                int idGuardado = await DatabaseHelper.UpsertActividadAsync(
                    _idActividad,
                    nombre,
                    string.IsNullOrWhiteSpace(TxtDescripcion.Text) ? null : TxtDescripcion.Text.Trim(),
                    string.IsNullOrWhiteSpace(TxtIcono.Text) ? null : TxtIcono.Text.Trim(),
                    tipo.Id, area.Id, nivel.Id,
                    puntos, xp, tiempo,
                    ChkActivo.IsChecked == true);

                GuardadoExitoso = true;
                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MostrarError("Error al guardar: " + ex.Message);
                BtnGuardar.IsEnabled = true;
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void MostrarError(string msg)
        {
            TxtError.Text = msg;
            TxtError.Visibility = Visibility.Visible;
        }
    }

    // VMs simples para los combos del dialog
    public class TipoActividadVM
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
    public class AreaVM
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }
    public class NivelVM
    {
        public int Id { get; set; }
        public string Nombre { get; set; } = "";
    }

    /// <summary>Fila ampliada para edición — trae los IDs de los joins.</summary>
    public class ActividadDetalle
    {
        public int Id { get; set; }
        public int IdTipo { get; set; }
        public int IdArea { get; set; }
        public int IdNivel { get; set; }
        public string Nombre { get; set; } = "";
        public string? Descripcion { get; set; }
        public string? Icono { get; set; }
        public int PuntosBase { get; set; }
        public int XpBase { get; set; }
        public int? TiempoSegundos { get; set; }
        public bool Activo { get; set; }
    }
}
