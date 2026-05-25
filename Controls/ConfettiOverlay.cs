using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LuminaKids.Controls
{
    /// <summary>
    /// Overlay liviano que dispara una "lluvia" de confeti.
    ///
    /// Uso desde XAML:
    ///   <ctrl:ConfettiOverlay x:Name="Confetti" IsHitTestVisible="False"/>
    /// Y luego desde code-behind:
    ///   Confetti.Burst();   // 25 partículas que caen + giran
    ///
    /// Diseño de rendimiento:
    ///   - Sólo se crean las 25 partículas durante el burst; al terminar la
    ///     animación, cada partícula se auto-remueve.
    ///   - Las animaciones son sobre TranslateTransform + RotateTransform +
    ///     Opacity → puro GPU, no toca layout.
    ///   - Sin DispatcherTimer permanente. Sin StarFieldCanvas tipo "siempre activo".
    /// </summary>
    public class ConfettiOverlay : Canvas
    {
        private readonly Random _rng = new Random();

        // Paleta tipo fiesta — colores vivos y contrastados.
        private static readonly Color[] Palette = new[]
        {
            Color.FromRgb(0xFF, 0xD8, 0x6E),
            Color.FromRgb(0xFF, 0x6F, 0x91),
            Color.FromRgb(0x6B, 0x5B, 0xFF),
            Color.FromRgb(0x27, 0xAE, 0x60),
            Color.FromRgb(0xFF, 0x9F, 0x42),
            Color.FromRgb(0x5D, 0xAD, 0xE2),
            Color.FromRgb(0xF8, 0xB7, 0x39),
        };

        public ConfettiOverlay()
        {
            IsHitTestVisible = false;
            ClipToBounds = true;
        }

        /// <summary>Dispara un burst de confeti. Llamar después de que el control esté visible.</summary>
        public void Burst(int count = 25)
        {
            // Si todavía no tenemos tamaño, esperamos al primer Loaded
            if (ActualWidth < 1 || ActualHeight < 1)
            {
                Dispatcher.BeginInvoke(new Action(() => Burst(count)), DispatcherPriority.Loaded);
                return;
            }

            double w = ActualWidth, h = ActualHeight;
            for (int i = 0; i < count; i++) SpawnParticle(w, h);
        }

        private void SpawnParticle(double w, double h)
        {
            // Rectángulo pequeño que será la "hoja" de confeti
            var color = Palette[_rng.Next(Palette.Length)];
            var brush = new SolidColorBrush(color);
            brush.Freeze();

            double size = 6 + _rng.NextDouble() * 8;
            var rect = new Rectangle
            {
                Width = size,
                Height = size * 0.6,
                Fill = brush,
                RadiusX = 1, RadiusY = 1,
            };

            // Inicio: ligeramente arriba del borde superior, X aleatoria
            double startX = _rng.NextDouble() * w;
            double startY = -20 - _rng.NextDouble() * 60;

            SetLeft(rect, startX);
            SetTop(rect, startY);

            // Transformaciones: translate vertical + rotación constante
            var translate = new TranslateTransform(0, 0);
            var rotate    = new RotateTransform(_rng.Next(360), size / 2, size * 0.3);
            var tg = new TransformGroup();
            tg.Children.Add(rotate);
            tg.Children.Add(translate);
            rect.RenderTransform = tg;

            Children.Add(rect);

            // Duración aleatoria entre 1.5 y 2.8 segundos
            double duration = 1.5 + _rng.NextDouble() * 1.3;
            // Desplazamiento horizontal pequeño (oscilación) para que no caigan en línea recta
            double driftX = (_rng.NextDouble() - 0.5) * 120;
            double endY = h + 40;

            var animY = new DoubleAnimation(0, endY - startY, new Duration(TimeSpan.FromSeconds(duration)))
            {
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseIn }
            };
            var animX = new DoubleAnimation(0, driftX, new Duration(TimeSpan.FromSeconds(duration)));
            var animRot = new DoubleAnimation(rotate.Angle, rotate.Angle + _rng.Next(360, 1080), new Duration(TimeSpan.FromSeconds(duration)));
            var animOp = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(duration)))
            {
                BeginTime = TimeSpan.FromSeconds(duration * 0.65)
            };

            Timeline.SetDesiredFrameRate(animY, 50);
            Timeline.SetDesiredFrameRate(animX, 30);
            Timeline.SetDesiredFrameRate(animRot, 30);
            Timeline.SetDesiredFrameRate(animOp, 20);

            animOp.Completed += (_, __) =>
            {
                try { Children.Remove(rect); } catch { }
            };

            translate.BeginAnimation(TranslateTransform.YProperty, animY);
            translate.BeginAnimation(TranslateTransform.XProperty, animX);
            rotate.BeginAnimation(RotateTransform.AngleProperty, animRot);
            rect.BeginAnimation(UIElement.OpacityProperty, animOp);
        }
    }
}
