using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class RecompensaDialog : Window
    {
        public string NombreResult { get; private set; } = "";
        public string DescripcionResult { get; private set; } = "";
        public string IconoResult { get; private set; } = "";
        public string CategoriaResult { get; private set; } = "";
        public int CostoResult { get; private set; }
        public string ValorResult { get; private set; } = "";

        private readonly Recompensa? _recompensaParaEditar;

        public RecompensaDialog(Recompensa? recompensa = null)
        {
            InitializeComponent();
            _recompensaParaEditar = recompensa;

            if (_recompensaParaEditar != null)
            {
                TxtDialogTitle.Text = "Editar Recompensa";
                TxtNombre.Text = _recompensaParaEditar.Nombre;
                TxtDescripcion.Text = _recompensaParaEditar.Descripcion ?? "";
                TxtIcono.Text = _recompensaParaEditar.Icono;
                TxtCosto.Text = _recompensaParaEditar.CostoSp.ToString();
                TxtValor.Text = _recompensaParaEditar.Valor;

                // Seleccionar categoría correspondiente
                foreach (ComboBoxItem item in CmbCategoria.Items)
                {
                    if (item.Tag?.ToString() == _recompensaParaEditar.Categoria)
                    {
                        item.IsSelected = true;
                        break;
                    }
                }

                if (!string.IsNullOrWhiteSpace(_recompensaParaEditar.Icono))
                {
                    TxtHeaderEmoji.Text = _recompensaParaEditar.Icono;
                }
            }
        }

        private void TitleBar_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                this.DragMove();
        }

        private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            string nombre = TxtNombre.Text.Trim();
            string desc = TxtDescripcion.Text.Trim();
            string icono = TxtIcono.Text.Trim();
            string costoStr = TxtCosto.Text.Trim();
            string valor = TxtValor.Text.Trim();

            if (string.IsNullOrEmpty(nombre))
            {
                LuminaDialog.Warning("El nombre es requerido.", "Validación", this);
                return;
            }

            if (string.IsNullOrEmpty(icono))
            {
                icono = "🎁";
            }

            if (!int.TryParse(costoStr, out int costo) || costo < 0)
            {
                LuminaDialog.Warning("El costo debe ser un número entero válido (positivo o cero).", "Validación", this);
                return;
            }

            string categoria = "avatar";
            if (CmbCategoria.SelectedItem is ComboBoxItem selectedItem)
            {
                categoria = selectedItem.Tag?.ToString() ?? "avatar";
            }

            NombreResult = nombre;
            DescripcionResult = desc;
            IconoResult = icono;
            CategoriaResult = categoria;
            CostoResult = costo;
            ValorResult = valor;

            DialogResult = true;
            Close();
        }

        private void TxtIcono_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (TxtHeaderEmoji != null)
            {
                if (TxtIcono.Text.Trim().Length > 0)
                {
                    TxtHeaderEmoji.Text = TxtIcono.Text.Trim();
                }
                else
                {
                    TxtHeaderEmoji.Text = "🎁";
                }
            }
        }
    }
}
