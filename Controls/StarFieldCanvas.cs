using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Windows.Shapes;

namespace LuminaKids.Controls
{
    /// <summary>
    /// Campo de estrellas optimizado al estilo "shooting star" (Spicetify-like).
    /// 
    /// FIXES v2 sobre la versión anterior:
    ///  • Debounce del SizeChanged (evita rebuilds en cada tick del layout).
    ///  • Tamaño del bitmap capeado (evita asignaciones GDI gigantes).
    ///  • Liberación explícita del bitmap viejo antes de crear uno nuevo.
    ///  • try/catch envolviendo todo Rebuild() para que un fallo del render
    ///    no tire la app entera (los errores GDI no son atrapables por el
    ///    AppDomain handler).
    ///  • Inicialización robusta: si SizeChanged llega antes de Loaded, igual
    ///    se inicializa.
    /// 
    /// Estrategia:
    ///  • Estrellas estáticas: 1 DrawingVisual → RenderTargetBitmap frozen → Image cacheado.
    ///  • Una sola Storyboard de Opacity simula el twinkle global.
    ///  • Estrellas fugaces: DispatcherTimer único + visuales auto-removibles.
    /// </summary>
    public class StarFieldCanvas : Canvas
    {
        // Límite duro de píxeles del bitmap (evita asignaciones gigantes accidentales).
        private const int MAX_BITMAP_WIDTH  = 1920;
        private const int MAX_BITMAP_HEIGHT = 1200;

        // ===== Propiedades de dependencia =====

        public static readonly DependencyProperty BackgroundBrushProperty =
            DependencyProperty.Register(nameof(BackgroundBrush), typeof(Brush), typeof(StarFieldCanvas),
                new PropertyMetadata(Brushes.Black, OnBgChanged));

        public Brush BackgroundBrush
        {
            get => (Brush)GetValue(BackgroundBrushProperty);
            set => SetValue(BackgroundBrushProperty, value);
        }

        public static readonly DependencyProperty StarColorProperty =
            DependencyProperty.Register(nameof(StarColor), typeof(Color), typeof(StarFieldCanvas),
                new PropertyMetadata(Colors.White, OnStarsChanged));

        public Color StarColor
        {
            get => (Color)GetValue(StarColorProperty);
            set => SetValue(StarColorProperty, value);
        }

        public static readonly DependencyProperty StarCountProperty =
            DependencyProperty.Register(nameof(StarCount), typeof(int), typeof(StarFieldCanvas),
                new PropertyMetadata(80, OnStarsChanged));

        public int StarCount
        {
            get => (int)GetValue(StarCountProperty);
            set => SetValue(StarCountProperty, value);
        }

        public static readonly DependencyProperty ShootingStarsEnabledProperty =
            DependencyProperty.Register(nameof(ShootingStarsEnabled), typeof(bool), typeof(StarFieldCanvas),
                new PropertyMetadata(true, OnShootingEnabledChanged));

        public bool ShootingStarsEnabled
        {
            get => (bool)GetValue(ShootingStarsEnabledProperty);
            set => SetValue(ShootingStarsEnabledProperty, value);
        }

        // ===== Estado interno =====

        private readonly Random _rng = new Random();
        private Rectangle? _bgRect;
        private Image? _starsLayer;
        private Canvas? _shootingLayer;
        private DispatcherTimer? _shootingTimer;
        private DispatcherTimer? _rebuildDebounce;   // debounce de rebuilds por SizeChanged
        private double _lastBuiltWidth, _lastBuiltHeight;
        private bool _hasBuilt;

        public StarFieldCanvas()
        {
            ClipToBounds = true;
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;
            IsHitTestVisible = false;

            Loaded   += OnLoaded;
            Unloaded += OnUnloaded;
            SizeChanged += OnSizeChanged;
        }

        // ===== Handlers de cambios en DPs =====

        // Cambio de SOLO el fondo: muy barato, no re-renderiza el bitmap de estrellas.
        private static void OnBgChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is StarFieldCanvas c && c._bgRect != null && e.NewValue is Brush b)
            {
                c._bgRect.Fill = b;
            }
        }

        // Cambio en el color o cantidad de estrellas: regenera el bitmap (caro pero raro).
        private static void OnStarsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is StarFieldCanvas c && c._hasBuilt)
            {
                c.ScheduleRebuild();
            }
        }

        private static void OnShootingEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is StarFieldCanvas c && c._hasBuilt)
            {
                if ((bool)e.NewValue) c.StartShootingTimer();
                else c.StopShootingTimer();
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_hasBuilt) TryBuild();
            if (ShootingStarsEnabled && _shootingTimer == null) StartShootingTimer();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopShootingTimer();
            StopRebuildDebounce();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Si nunca se ha construido y ya tenemos tamaño válido, construir inmediato.
            if (!_hasBuilt && ActualWidth > 1 && ActualHeight > 1)
            {
                TryBuild();
                return;
            }

            // Si ya estaba construido y el tamaño cambió suficientemente, schedule un rebuild
            // (debounceado para no rebuildear durante animaciones / resizes continuos).
            if (_hasBuilt &&
                (Math.Abs(ActualWidth - _lastBuiltWidth) > 4 ||
                 Math.Abs(ActualHeight - _lastBuiltHeight) > 4))
            {
                ScheduleRebuild();
            }
        }

        private void ScheduleRebuild()
        {
            StopRebuildDebounce();
            _rebuildDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _rebuildDebounce.Tick += (_, __) =>
            {
                StopRebuildDebounce();
                TryBuild();
            };
            _rebuildDebounce.Start();
        }

        private void StopRebuildDebounce()
        {
            if (_rebuildDebounce != null)
            {
                _rebuildDebounce.Stop();
                _rebuildDebounce = null;
            }
        }

        /// <summary>
        /// Construye o reconstruye el campo de estrellas. Encapsulado en try/catch
        /// para que un fallo del render no tire la aplicación entera.
        /// </summary>
        private void TryBuild()
        {
            try
            {
                double w = ActualWidth, h = ActualHeight;
                if (w < 1 || h < 1) return;

                // Limpiar visuales viejos: importante para liberar el RenderTargetBitmap.
                if (_starsLayer != null)
                {
                    _starsLayer.BeginAnimation(UIElement.OpacityProperty, null);
                    _starsLayer.Source = null;
                }
                Children.Clear();
                _bgRect = null;
                _starsLayer = null;
                _shootingLayer = null;

                // 1) Fondo
                _bgRect = new Rectangle { Width = w, Height = h, Fill = BackgroundBrush };
                SetLeft(_bgRect, 0); SetTop(_bgRect, 0);
                Children.Add(_bgRect);

                // 2) Estrellas estáticas (bitmap)
                var bmp = BuildStarsBitmap(w, h);
                if (bmp != null)
                {
                    _starsLayer = new Image
                    {
                        Width = w,
                        Height = h,
                        Source = bmp,
                        IsHitTestVisible = false,
                        Stretch = Stretch.Fill
                    };

                    var twinkle = new DoubleAnimation
                    {
                        From = 0.78, To = 1.0,
                        Duration = new Duration(TimeSpan.FromSeconds(2.2)),
                        AutoReverse = true,
                        RepeatBehavior = RepeatBehavior.Forever,
                        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                    };
                    Timeline.SetDesiredFrameRate(twinkle, 24);
                    _starsLayer.BeginAnimation(UIElement.OpacityProperty, twinkle);

                    SetLeft(_starsLayer, 0); SetTop(_starsLayer, 0);
                    Children.Add(_starsLayer);
                }

                // 3) Capa de fugaces (vacía)
                _shootingLayer = new Canvas { Width = w, Height = h, IsHitTestVisible = false };
                SetLeft(_shootingLayer, 0); SetTop(_shootingLayer, 0);
                Children.Add(_shootingLayer);

                _lastBuiltWidth = w;
                _lastBuiltHeight = h;
                _hasBuilt = true;
            }
            catch
            {
                // Si algo falla en GPU/GDI, nos quedamos sin estrellas pero la app vive.
                // No re-tirar nunca: este código corre desde el constructor (vía Loaded)
                // y un throw cerraría la app.
            }
        }

        /// <summary>
        /// Construye el bitmap. Devuelve null si el render falla (por ejemplo, OOM en GDI).
        /// El tamaño se capea para evitar asignaciones grotescas en pantallas grandes.
        /// </summary>
        private ImageSource? BuildStarsBitmap(double w, double h)
        {
            try
            {
                // Capeamos el tamaño del bitmap. Como lo escalamos al ActualSize via Image.Stretch,
                // un bitmap más chico se ve igual (las estrellas son chiquitas y no se nota).
                int pw = (int)Math.Min(MAX_BITMAP_WIDTH,  Math.Max(1, w));
                int ph = (int)Math.Min(MAX_BITMAP_HEIGHT, Math.Max(1, h));

                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    var c0 = StarColor;
                    var brushMain = new SolidColorBrush(c0); brushMain.Freeze();
                    var brushSoft = new SolidColorBrush(Color.FromArgb(160, c0.R, c0.G, c0.B)); brushSoft.Freeze();
                    var brushHalo = new SolidColorBrush(Color.FromArgb(40,  c0.R, c0.G, c0.B)); brushHalo.Freeze();

                    int n = Math.Max(10, Math.Min(StarCount, 200)); // tope defensivo
                    for (int i = 0; i < n; i++)
                    {
                        double x = _rng.NextDouble() * pw;
                        double y = _rng.NextDouble() * ph;
                        double r = _rng.Next(3) switch { 0 => 0.8, 1 => 1.2, _ => 1.7 };

                        dc.DrawEllipse(brushHalo, null, new Point(x, y), r * 3, r * 3);
                        dc.DrawEllipse(brushSoft, null, new Point(x, y), r * 1.6, r * 1.6);
                        dc.DrawEllipse(brushMain, null, new Point(x, y), r, r);
                    }
                }

                var rtb = new RenderTargetBitmap(pw, ph, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);
                rtb.Freeze();
                return rtb;
            }
            catch
            {
                return null;
            }
        }

        // ===== Estrellas fugaces =====

        private void StartShootingTimer()
        {
            StopShootingTimer();
            _shootingTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            _shootingTimer.Tick += OnShootingTick;
            _shootingTimer.Start();
        }

        private void StopShootingTimer()
        {
            if (_shootingTimer != null)
            {
                _shootingTimer.Stop();
                _shootingTimer.Tick -= OnShootingTick;
                _shootingTimer = null;
            }
        }

        private void OnShootingTick(object? sender, EventArgs e)
        {
            try
            {
                if (_shootingLayer == null) return;

                // 25% de probabilidad de dos al mismo tiempo
                int cant = _rng.NextDouble() < 0.25 ? 2 : 1;
                for (int i = 0; i < cant; i++) SpawnShootingStar();

                // Tope defensivo: nunca más de 8 fugaces simultáneas
                while (_shootingLayer.Children.Count > 8)
                    _shootingLayer.Children.RemoveAt(0);

                if (_shootingTimer != null)
                    _shootingTimer.Interval = TimeSpan.FromMilliseconds(_rng.Next(900, 2500));
            }
            catch
            {
                // Silenciar — no queremos crashear la app por una fugaz.
            }
        }

        private void SpawnShootingStar()
        {
            if (_shootingLayer == null) return;
            double w = ActualWidth, h = ActualHeight;
            if (w < 10 || h < 10) return;

            double startX = w * (0.55 + _rng.NextDouble() * 0.45);
            double startY = -10;
            double travel = w * 0.9 + 200;

            var head = new Ellipse { Width = 4, Height = 4, Fill = new SolidColorBrush(StarColor) };
            var tail = new Rectangle
            {
                Width = 280, Height = 1.2,
                Fill = new LinearGradientBrush(
                    StarColor,
                    Color.FromArgb(0, StarColor.R, StarColor.G, StarColor.B),
                    new Point(0, 0.5), new Point(1, 0.5))
            };
            SetLeft(tail, -280);
            SetTop(tail, 1.4);

            var group = new Canvas { Width = 4, Height = 4 };
            group.Children.Add(tail);
            group.Children.Add(head);

            var translate = new TranslateTransform(startX, startY);
            var rotate    = new RotateTransform(135, 2, 2);
            var tg = new TransformGroup();
            tg.Children.Add(rotate);
            tg.Children.Add(translate);
            group.RenderTransform = tg;

            _shootingLayer.Children.Add(group);

            double duration = 0.9 + _rng.NextDouble() * 1.4;
            double dx = -travel * Math.Cos(Math.PI / 4);
            double dy =  travel * Math.Sin(Math.PI / 4);

            var animX = new DoubleAnimation(startX, startX + dx, new Duration(TimeSpan.FromSeconds(duration)))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            var animY = new DoubleAnimation(startY, startY + dy, new Duration(TimeSpan.FromSeconds(duration)))
            { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseIn } };
            var animOp = new DoubleAnimation(1, 0, new Duration(TimeSpan.FromSeconds(duration)))
            { BeginTime = TimeSpan.FromSeconds(duration * 0.7) };

            Timeline.SetDesiredFrameRate(animX, 60);
            Timeline.SetDesiredFrameRate(animY, 60);
            Timeline.SetDesiredFrameRate(animOp, 30);

            animOp.Completed += (_, __) =>
            {
                try { _shootingLayer?.Children.Remove(group); }
                catch { /* visual ya removido */ }
            };

            translate.BeginAnimation(TranslateTransform.XProperty, animX);
            translate.BeginAnimation(TranslateTransform.YProperty, animY);
            group.BeginAnimation(UIElement.OpacityProperty, animOp);
        }
    }
}
