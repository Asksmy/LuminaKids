using System.Windows;
using System.Windows.Media.Effects;

namespace LuminaKids
{
    public partial class RachaRewardDialog : Window
    {
        public RachaRewardDialog(int dias)
        {
            InitializeComponent();
            TxtTitulo.Text = $"¡RACHA DE {dias} DÍAS!";
            
            System.Media.SystemSounds.Exclamation.Play();
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
