using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LuminaKids.Data;
using LuminaKids.Models;

namespace LuminaKids
{
    public partial class DiagnosticoInicialWindow : Window
    {
        private readonly Usuario _usuario;
        private int _preguntaActual;
        private int _correctas;
        private readonly List<PreguntaDiagnostico> _preguntas;
        private readonly Dictionary<string, int> _aciertoPorArea = new();
        private readonly Dictionary<string, int> _totalPorArea = new();

        private class PreguntaDiagnostico
        {
            public string Area { get; set; } = "";
            public string AreaEmoji { get; set; } = "";
            public string Emoji { get; set; } = "🤔";
            public string Texto { get; set; } = "";
            public string Correcta { get; set; } = "";
            public List<string> Opciones { get; set; } = new();
        }

        public bool DiagnosticoCompletado { get; private set; }

        public DiagnosticoInicialWindow(Usuario usuario)
        {
            InitializeComponent();
            _usuario = usuario;

            _preguntas = new List<PreguntaDiagnostico>
            {
                // Matemáticas (2)
                new PreguntaDiagnostico {
                    Area = "Matematicas", AreaEmoji = "📐 Matemáticas", Emoji = "➕",
                    Texto = "¿Cuánto es 8 + 5?",
                    Correcta = "13",
                    Opciones = new List<string> { "13", "12", "14", "11" }
                },
                new PreguntaDiagnostico {
                    Area = "Matematicas", AreaEmoji = "📐 Matemáticas", Emoji = "✖️",
                    Texto = "¿Cuánto es 6 × 3?",
                    Correcta = "18",
                    Opciones = new List<string> { "18", "15", "21", "16" }
                },
                // Lectura (2)
                new PreguntaDiagnostico {
                    Area = "Lectura", AreaEmoji = "📖 Lectura", Emoji = "📚",
                    Texto = "En \"El gato come pescado\", ¿cuál es el sujeto?",
                    Correcta = "El gato",
                    Opciones = new List<string> { "El gato", "come", "pescado", "El" }
                },
                new PreguntaDiagnostico {
                    Area = "Lectura", AreaEmoji = "📖 Lectura", Emoji = "📖",
                    Texto = "Un sinónimo de \"feliz\" es:",
                    Correcta = "alegre",
                    Opciones = new List<string> { "alegre", "triste", "enojado", "aburrido" }
                },
                // Ciencias (2)
                new PreguntaDiagnostico {
                    Area = "Ciencias", AreaEmoji = "🔬 Ciencias", Emoji = "❤️",
                    Texto = "¿Qué órgano bombea la sangre?",
                    Correcta = "Corazón",
                    Opciones = new List<string> { "Corazón", "Pulmón", "Estómago", "Hígado" }
                },
                new PreguntaDiagnostico {
                    Area = "Ciencias", AreaEmoji = "🔬 Ciencias", Emoji = "🪐",
                    Texto = "¿Cuál es el planeta más grande del sistema solar?",
                    Correcta = "Júpiter",
                    Opciones = new List<string> { "Júpiter", "Saturno", "Tierra", "Marte" }
                },
                // SocioEmocional (2)
                new PreguntaDiagnostico {
                    Area = "SocioEmocional", AreaEmoji = "💝 Socioemocional", Emoji = "😊",
                    Texto = "¿Qué emoción muestra una cara sonriente?",
                    Correcta = "Felicidad",
                    Opciones = new List<string> { "Felicidad", "Tristeza", "Miedo", "Enojo" }
                },
                new PreguntaDiagnostico {
                    Area = "SocioEmocional", AreaEmoji = "💝 Socioemocional", Emoji = "🤝",
                    Texto = "Tu amigo está triste. ¿Qué es lo mejor?",
                    Correcta = "Acercarme y preguntar si está bien",
                    Opciones = new List<string> { "Acercarme y preguntar si está bien", "Ignorarlo", "Reírme", "Alejarme" }
                },
            };

            // Shuffle questions
            var rnd = new Random();
            var shuffled = _preguntas.OrderBy(_ => rnd.Next()).ToList();
            _preguntas.Clear();
            _preguntas.AddRange(shuffled);

            // Initialize counters
            foreach (var p in _preguntas)
            {
                if (!_aciertoPorArea.ContainsKey(p.Area))
                {
                    _aciertoPorArea[p.Area] = 0;
                    _totalPorArea[p.Area] = 0;
                }
                _totalPorArea[p.Area]++;
            }

            MostrarPregunta();
        }

        private void MostrarPregunta()
        {
            if (_preguntaActual >= _preguntas.Count)
            {
                MostrarResultados();
                return;
            }

            var p = _preguntas[_preguntaActual];

            // Update progress
            TxtProgreso.Text = $"Pregunta {_preguntaActual + 1} de {_preguntas.Count}";
            TxtAreaActual.Text = p.AreaEmoji;
            TxtEmojiPregunta.Text = p.Emoji;
            TxtPregunta.Text = p.Texto;

            // Animate progress bar
            double pct = (double)_preguntaActual / _preguntas.Count;
            var parentBorder = BarProgreso.Parent as Border;
            double maxWidth = parentBorder?.ActualWidth > 0 ? parentBorder.ActualWidth : 400;
            var anim = new DoubleAnimation(maxWidth * pct, TimeSpan.FromMilliseconds(400))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            BarProgreso.BeginAnimation(WidthProperty, anim);

            // Shuffle and create option buttons
            PanelOpciones.Children.Clear();
            var rnd = new Random();
            var shuffledOpts = p.Opciones.OrderBy(_ => rnd.Next()).ToList();
            foreach (var opt in shuffledOpts)
            {
                var btn = new Button
                {
                    Content = opt,
                    Padding = new Thickness(16, 14, 16, 14),
                    Margin = new Thickness(6),
                    FontSize = 16,
                    FontWeight = FontWeights.SemiBold,
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F3EEFF")),
                    Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#4A3080")),
                    BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D6C4F5")),
                    BorderThickness = new Thickness(2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Tag = opt
                };

                // Corner radius via style
                var style = new Style(typeof(Border));
                style.Setters.Add(new Setter(Border.CornerRadiusProperty, new CornerRadius(12)));
                btn.Resources.Add(typeof(Border), style);

                btn.Click += BtnOpcion_Click;
                PanelOpciones.Children.Add(btn);
            }
        }

        private async void BtnOpcion_Click(object sender, RoutedEventArgs e)
        {
            if (sender is not Button btn) return;
            string seleccion = btn.Tag?.ToString() ?? "";
            var p = _preguntas[_preguntaActual];

            // Disable all buttons
            foreach (var child in PanelOpciones.Children)
            {
                if (child is Button b) b.IsEnabled = false;
            }

            bool correcto = seleccion == p.Correcta;
            if (correcto)
            {
                _correctas++;
                _aciertoPorArea[p.Area]++;
                btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D4F4D4"));
                btn.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
            }
            else
            {
                btn.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FCD4D4"));
                btn.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));

                // Highlight correct answer
                foreach (var child in PanelOpciones.Children)
                {
                    if (child is Button b && b.Tag?.ToString() == p.Correcta)
                    {
                        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#D4F4D4"));
                        b.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
                    }
                }
            }

            _preguntaActual++;

            // Small delay before next question
            await System.Threading.Tasks.Task.Delay(correcto ? 800 : 1200);
            MostrarPregunta();
        }

        private async void MostrarResultados()
        {
            PanelPregunta.Visibility = Visibility.Collapsed;
            PanelResultado.Visibility = Visibility.Visible;

            // Build results summary
            var lines = new List<string>();
            lines.Add($"Respondiste correctamente {_correctas} de {_preguntas.Count} preguntas.\n");

            foreach (var area in _aciertoPorArea.Keys)
            {
                int aciertos = _aciertoPorArea[area];
                int total = _totalPorArea[area];
                string emoji = aciertos == total ? "🌟" : aciertos > 0 ? "🔄" : "📚";
                string nombre = area switch
                {
                    "Matematicas" => "Matemáticas",
                    "Lectura" => "Lectura",
                    "Ciencias" => "Ciencias",
                    "SocioEmocional" => "Socioemocional",
                    _ => area
                };
                lines.Add($"{emoji} {nombre}: {aciertos}/{total}");
            }

            lines.Add("\n¡Tu camino de aprendizaje está personalizado!");
            TxtResultadoDetalle.Text = string.Join("\n", lines);

            // Adjust BKT based on diagnostic
            try
            {
                // Build area results: area name -> passed (bool)
                var resultados = new Dictionary<string, bool>();
                foreach (var area in _aciertoPorArea.Keys)
                {
                    resultados[area] = _aciertoPorArea[area] > 0;
                }

                await DatabaseHelper.AjustarBKTSegunDiagnosticoAsync(_usuario.Id, resultados);
                await DatabaseHelper.MarcarDiagnosticoCompletadoAsync(_usuario.Id);
                DiagnosticoCompletado = true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al ajustar BKT: {ex.Message}");
                DiagnosticoCompletado = true; // Still mark as done to not block the user
            }
        }

        private void BtnComenzar_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }
    }
}
