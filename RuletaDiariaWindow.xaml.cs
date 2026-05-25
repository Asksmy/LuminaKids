using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Animation;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class RuletaDiariaWindow : Window
    {
        private Usuario _usuario;
        private Random _rnd = new Random();
        private int _premioGanado = 0;

        public RuletaDiariaWindow(Usuario usuario)
        {
            InitializeComponent();
            _usuario = usuario;
        }

        private void BtnGirar_Click(object sender, RoutedEventArgs e)
        {
            BtnGirar.IsEnabled = false;

            // Segmentos en el XAML (cada uno ocupa 90°, la flecha apunta ARRIBA = 0°):
            //   Rojo   (50★)    → ocupa   0° a  90°  → centro en  45° → para quedar bajo la flecha hay que rotar -45°  (o 315°)
            //   Verde  (100★)   → ocupa  90° a 180°  → centro en 135° → rotar -135° (o 225°)
            //   Azul   (200★)   → ocupa 180° a 270°  → centro en 225° → rotar -225° (o 135°)
            //   Morado (Jackpot)→ ocupa 270° a 360°  → centro en 315° → rotar -315° (o  45°)
            //
            // anguloObjetivo = grados que hay que rotar la ruleta para que ESE segmento quede arriba.

            int roll = Random.Shared.Next(100);
            int anguloObjetivo;

            // Los premios deben COINCIDIR con las etiquetas visibles en la ruleta:
            // Rojo  = "50⭐" | Verde = "100⭐" | Azul = "200⭐" | Morado = "¡Jackpot!" (500)
            if (roll < 50)        { _premioGanado = 50;  anguloObjetivo = 315; }  // Rojo   50★
            else if (roll < 80)   { _premioGanado = 100; anguloObjetivo = 225; }  // Verde  100★
            else if (roll < 95)   { _premioGanado = 200; anguloObjetivo = 135; }  // Azul   200★
            else                  { _premioGanado = 500; anguloObjetivo = 45;  }  // Morado Jackpot (500)

            // Desplazamiento aleatorio dentro del cuadrante de 90° (±35° desde el centro, dejando 10° de margen de seguridad)
            int offset = Random.Shared.Next(-35, 36);

            // 5 vueltas completas + ángulo objetivo + desplazamiento para que siempre gire vistosamente de forma orgánica
            double anguloFinal = 5 * 360 + anguloObjetivo + offset;

            var anim = new DoubleAnimation
            {
                From = 0,
                To = anguloFinal,
                Duration = TimeSpan.FromSeconds(4),
                EasingFunction = new QuarticEase { EasingMode = EasingMode.EaseOut }
            };

            anim.Completed += Anim_Completed;
            RuletaTransform.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, anim);
        }

        private async void Anim_Completed(object? sender, EventArgs e)
        {
            BtnGirar.Visibility = Visibility.Collapsed;
            BtnCerrar.Visibility = Visibility.Visible;

            string nombrePremio = _premioGanado >= 500 ? "¡JACKPOT! 500" : _premioGanado.ToString();
            LuminaDialog.Success($"¡Felicidades!\nHas ganado {nombrePremio} ⭐ StarPoints en la Ruleta Diaria.", "Premio Ganado");

            try
            {
                // Actually save the won points to the database
                await DatabaseHelper.AgregarStarPointsAsync(_usuario.Id, _premioGanado);
                await DatabaseHelper.AvanzarMisionesAsync(_usuario.Id, "Ruleta", _premioGanado);
                // Marcar la ruleta como usada HOY (persistente en BD, no abusable).
                await DatabaseHelper.MarcarRuletaUsadaHoyAsync(_usuario.Id);
            }
            catch { }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }
    }
}
