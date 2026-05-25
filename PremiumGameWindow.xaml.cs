using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace LuminaKids
{
    public partial class PremiumGameWindow : Window
    {
        private DispatcherTimer _gameTimer = new DispatcherTimer();
        private bool _moveLeft, _moveRight;
        private List<Rectangle> _lasers = new List<Rectangle>();
        private List<Border> _enemies = new List<Border>();
        private List<Rectangle> _particles = new List<Rectangle>();
        private int _score = 0;
        private int _vidas = 3;
        private bool _isClosing = false;
        private Random _rnd = new Random();
        private double _enemySpeed = 3.0;
        private int _enemySpawnRate = 60; // Frames between spawns
        private int _frameCount = 0;

        public int PuntajeFinal => Math.Min(100, _score * 5); // Cada asteroide da 5%
        public int EstrellasGanadas => Math.Min(50, _score * 2); // Hasta 50 SP extra

        public PremiumGameWindow()
        {
            InitializeComponent();
            CrearFondoEstrellas();
            
            _gameTimer.Interval = TimeSpan.FromMilliseconds(16); // ~60 FPS
            _gameTimer.Tick += GameLoop;
            _gameTimer.Start();
            
            Closing += (s, e) => { _isClosing = true; _gameTimer.Stop(); };
        }

        private void CrearFondoEstrellas()
        {
            for (int i = 0; i < 100; i++)
            {
                var star = new Ellipse
                {
                    Width = _rnd.Next(1, 4),
                    Height = _rnd.Next(1, 4),
                    Fill = Brushes.White,
                    Opacity = _rnd.NextDouble()
                };
                Canvas.SetLeft(star, _rnd.Next(0, 1000));
                Canvas.SetTop(star, _rnd.Next(0, 700));
                BgCanvas.Children.Add(star);
            }
        }

        private void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Left) _moveLeft = true;
            if (e.Key == Key.Right) _moveRight = true;
            if (e.Key == Key.Space && OverlayFin.Visibility == Visibility.Collapsed) Shoot();
        }

        private void Window_KeyUp(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Left) _moveLeft = false;
            if (e.Key == Key.Right) _moveRight = false;
        }

        private void Shoot()
        {
            var laser = new Rectangle
            {
                Width = 6, Height = 20,
                Fill = (SolidColorBrush)new BrushConverter().ConvertFrom("#66FCF1")!,
                RadiusX = 3, RadiusY = 3
            };
            laser.Effect = new DropShadowEffect { Color = (Color)ColorConverter.ConvertFromString("#66FCF1"), BlurRadius = 10, ShadowDepth = 0 };
            
            Canvas.SetLeft(laser, Canvas.GetLeft(Player) + Player.Width / 2 - 3);
            Canvas.SetTop(laser, Canvas.GetTop(Player) - 20);
            
            GameCanvas.Children.Add(laser);
            _lasers.Add(laser);
        }

        private void SpawnEnemy()
        {
            var emojis = new[] { "☄️", "🛸", "👾", "🛰️" };
            var enemyText = new TextBlock
            {
                Text = emojis[_rnd.Next(emojis.Length)],
                FontSize = 40,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            var enemy = new Border
            {
                Width = 52, Height = 52,
                CornerRadius = new System.Windows.CornerRadius(8),
                Background = new SolidColorBrush(Color.FromArgb(120, 220, 30, 30)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(255, 60, 60)),
                BorderThickness = new System.Windows.Thickness(2),
                Child = enemyText,
                Tag = "Enemy"
            };
            enemy.Effect = new System.Windows.Media.Effects.DropShadowEffect
            {
                Color = Color.FromRgb(255, 0, 0),
                BlurRadius = 18,
                ShadowDepth = 0,
                Opacity = 0.9
            };

            Canvas.SetLeft(enemy, _rnd.Next(20, 930));
            Canvas.SetTop(enemy, -60);

            GameCanvas.Children.Add(enemy);
            _enemies.Add(enemy);
        }

        private void CreateExplosion(double x, double y)
        {
            for (int i = 0; i < 10; i++)
            {
                var p = new Rectangle { Width = 6, Height = 6, Fill = Brushes.Orange, Tag = new Point((_rnd.NextDouble()-0.5)*10, (_rnd.NextDouble()-0.5)*10) };
                Canvas.SetLeft(p, x); Canvas.SetTop(p, y);
                GameCanvas.Children.Add(p);
                _particles.Add(p);
            }
        }

        private void GameLoop(object? sender, EventArgs e)
        {
            if (_isClosing) return;
            _frameCount++;

            // Movimiento jugador
            if (_moveLeft && Canvas.GetLeft(Player) > 0)
                Canvas.SetLeft(Player, Canvas.GetLeft(Player) - 8);
            if (_moveRight && Canvas.GetLeft(Player) + Player.Width < GameCanvas.ActualWidth)
                Canvas.SetLeft(Player, Canvas.GetLeft(Player) + 8);

            // Spawn enemigos
            if (_frameCount % _enemySpawnRate == 0)
            {
                SpawnEnemy();
                if (_enemySpawnRate > 20) _enemySpawnRate--; // Dificultad progresiva
                _enemySpeed += 0.05;
            }

            // Mover Lasers
            for (int i = _lasers.Count - 1; i >= 0; i--)
            {
                var l = _lasers[i];
                Canvas.SetTop(l, Canvas.GetTop(l) - 15);
                if (Canvas.GetTop(l) < -20)
                {
                    GameCanvas.Children.Remove(l);
                    _lasers.RemoveAt(i);
                }
            }

            // Mover Partículas
            for (int i = _particles.Count - 1; i >= 0; i--)
            {
                var p = _particles[i];
                var vel = (Point)p.Tag;
                Canvas.SetLeft(p, Canvas.GetLeft(p) + vel.X);
                Canvas.SetTop(p, Canvas.GetTop(p) + vel.Y);
                p.Opacity -= 0.05;
                if (p.Opacity <= 0)
                {
                    GameCanvas.Children.Remove(p);
                    _particles.RemoveAt(i);
                }
            }

            // Mover Enemigos y Colisiones
            Rect playerRect = new Rect(Canvas.GetLeft(Player), Canvas.GetTop(Player), Player.Width, Player.Height);
            
            for (int i = _enemies.Count - 1; i >= 0; i--)
            {
                var enemy = _enemies[i];
                Canvas.SetTop(enemy, Canvas.GetTop(enemy) + _enemySpeed);
                Rect enemyRect = new Rect(Canvas.GetLeft(enemy), Canvas.GetTop(enemy), 52, 52);

                // Colisión con jugador
                if (playerRect.IntersectsWith(enemyRect))
                {
                    _vidas--;
                    TxtVidas.Text = _vidas.ToString();
                    CreateExplosion(Canvas.GetLeft(enemy), Canvas.GetTop(enemy));
                    GameCanvas.Children.Remove(enemy);
                    _enemies.RemoveAt(i);
                    
                    if (_vidas <= 0) GameOver();
                    continue;
                }

                // Fuera de pantalla — le quitamos una vida al jugador
                if (Canvas.GetTop(enemy) > 700)
                {
                    _vidas--;
                    TxtVidas.Text = _vidas.ToString();
                    CreateExplosion(Canvas.GetLeft(enemy), Canvas.GetTop(enemy) - 20);
                    GameCanvas.Children.Remove(enemy);
                    _enemies.RemoveAt(i);
                    if (_vidas <= 0) GameOver();
                    continue;
                }

                // Colisión con lasers
                for (int j = _lasers.Count - 1; j >= 0; j--)
                {
                    var l = _lasers[j];
                    Rect laserRect = new Rect(Canvas.GetLeft(l), Canvas.GetTop(l), l.Width, l.Height);
                    if (laserRect.IntersectsWith(enemyRect))
                    {
                        _score++;
                        TxtScore.Text = _score.ToString();
                        CreateExplosion(Canvas.GetLeft(enemy), Canvas.GetTop(enemy));
                        
                        GameCanvas.Children.Remove(enemy);
                        _enemies.RemoveAt(i);
                        GameCanvas.Children.Remove(l);
                        _lasers.RemoveAt(j);
                        break;
                    }
                }
            }
        }

        private void GameOver()
        {
            _gameTimer.Stop();
            TxtInstrucciones.Visibility = Visibility.Collapsed;
            OverlayFin.Visibility = Visibility.Visible;
            TxtFinalScore.Text = $"Puntuación: {_score}\nXP Ganada: {PuntajeFinal}%\nStar Points: +{EstrellasGanadas}";
        }

        private void BtnTerminar_Click(object sender, RoutedEventArgs e)
        {
            _gameTimer.Stop();
            try { DialogResult = true; } catch { }
            Close();
        }
    }
}
