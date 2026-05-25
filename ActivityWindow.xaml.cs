using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LuminaKids.Data;
using LuminaKids.Models;
using LuminaKids.Themes;

namespace LuminaKids
{
    public partial class ActivityWindow : Window
    {
        private readonly Actividad _actividad = null!;
        private readonly Usuario _usuario = null!;
        private readonly DispatcherTimer _timer = null!;
        private int _tiempoRestante;
        private int _preguntaActual;
        private int _correctas;
        private int _totalPreguntas = 5;
        private List<PreguntaGenerada> _preguntas = new();
                private DateTime _inicio;
        private DateTime? _inicioJuego;
        private string _nivelDificultad = "Facil";
        private bool _esTarea;
        private System.Speech.Synthesis.SpeechSynthesizer? _tts;
        
        // Anti-Repetition Tracker
        private HashSet<string> _preguntasVistasHoy = new();
        private List<string> _conceptosFallados = new();
        private int _fallosConsecutivos;

        public ActivityWindow(Actividad actividad, Usuario usuario)
        {
            try
            {
                InitializeComponent();
                _actividad = actividad;
                _usuario = usuario;
                _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _timer.Tick += Timer_Tick;
                _inicio = DateTime.Now;

                _nivelDificultad = (actividad.Nivel ?? "Facil").ToLower();
                if (_nivelDificultad.Contains("dificil") || _nivelDificultad.Contains("dif")) _totalPreguntas = 7;
                else if (_nivelDificultad.Contains("medio")) _totalPreguntas = 6;

                TxtNombreActividad.Text = actividad.Nombre ?? "Actividad";
                TxtIconoActividad.Text = Helpers.IconHelper.GetActividadIcon(actividad.Nombre);
                TxtAreaNivel.Text = $"{actividad.Area} · {actividad.Nivel} · {actividad.Tipo}";
                TxtPuntosBase.Text = $"+{actividad.PuntosBase} ⭐";
                _tiempoRestante = actividad.TiempoSegundos ?? 90;
                TxtTimer.Text = _tiempoRestante.ToString();
                TxtFeedbackEmoji.Text = "";

                _esTarea = new[] { "Calculo", "Cálculo", "Logica", "Lógica", "Lectura", "Reconocimiento emocional" }
                    .Contains(actividad.Tipo, StringComparer.OrdinalIgnoreCase);

                if (_esTarea)
                {
                    TimerBorder.Visibility = Visibility.Collapsed;
                }

                // TTS: disponible cuando hay preguntas nativas (no HTML game)
                string? gameFile = GetMinigameFile(actividad.Nombre ?? "");
                if (gameFile == null)
                {
                    try
                    {
                        _tts = new System.Speech.Synthesis.SpeechSynthesizer();
                        _tts.SetOutputToDefaultAudioDevice();
                        _tts.Rate = -1; // Ligéramente más lento, mejor para niños
                        foreach (var v in _tts.GetInstalledVoices())
                            if (v.VoiceInfo.Culture.Name.StartsWith("es", StringComparison.OrdinalIgnoreCase))
                            { _tts.SelectVoice(v.VoiceInfo.Name); break; }
                        TtsBorder.Visibility = Visibility.Visible;
                    }
                    catch { _tts = null; }
                }

                // FIX 8: Adapt ExplicacionBorder to theme
                ApplyExplicacionTheme();
                ThemeManager.ThemeChanged += (s2, e2) => Dispatcher.Invoke(ApplyExplicacionTheme);

                Loaded += ActivityWindow_Loaded;
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al iniciar la actividad: {ex.Message}");
            }
        }

        private async void ActivityWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // FIX 9: Show learning objectives for 2.5s
                string objetivo = ObtenerObjetivoActividad(_actividad);
                if (!string.IsNullOrEmpty(objetivo))
                {
                    TxtObjetivos.Text = objetivo;
                    PanelObjetivos.Visibility = Visibility.Visible;
                    await System.Threading.Tasks.Task.Delay(2500);
                    PanelObjetivos.Visibility = Visibility.Collapsed;
                }

                string? gameFile = GetMinigameFile(_actividad.Nombre ?? "");
                if (gameFile != null)
                {
                    PanelPregunta.Visibility = Visibility.Collapsed;
                    Browser.Visibility = Visibility.Visible;
                    TxtProgreso.Text = "Minijuego en curso";
                    TxtTimer.Text = "--";
                    _timer.Stop();
                    InicializarNavegadorConArchivo(gameFile);
                }
                else
                {
                    await GenerarPreguntasAsync();
                    MostrarPregunta();
                    _timer.Start();
                }
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al cargar la actividad: {ex.Message}");
            }
        }

        protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
        {
            base.OnKeyDown(e);
            // Forward arrow keys to WebView2 (fixes maze keyboard navigation)
            if (Browser.Visibility == Visibility.Visible)
            {
                string? jsKey = e.Key switch
                {
                    System.Windows.Input.Key.Up    => "ArrowUp",
                    System.Windows.Input.Key.Down  => "ArrowDown",
                    System.Windows.Input.Key.Left  => "ArrowLeft",
                    System.Windows.Input.Key.Right => "ArrowRight",
                    _ => null
                };
                if (jsKey != null)
                {
                    e.Handled = true;
                    _ = Browser.CoreWebView2?.ExecuteScriptAsync(
                        $"document.dispatchEvent(new KeyboardEvent('keydown', {{key:'{jsKey}', bubbles:true}}));");
                }
            }
        }

        private void Timer_Tick(object? sender, EventArgs e)
        {
            if (_esTarea) return; // No timer logic in tasks

            _tiempoRestante--;
            TxtTimer.Text = _tiempoRestante.ToString();
            if (_tiempoRestante <= 10)
            {
                TxtTimer.Foreground = new SolidColorBrush(Colors.Red);
                TimerBorder.Background = _tiempoRestante % 2 == 0
                    ? new SolidColorBrush(Color.FromRgb(255, 232, 232))
                    : Brushes.White;
            }
            if (_tiempoRestante <= 0) { _timer.Stop(); FinalizarActividad(); }
        }

        private static string? GetMinigameFile(string nombre)
        {
            string lw = (nombre ?? "").ToLower().Trim();
            if (string.IsNullOrEmpty(lw)) return null;

            // ============ MOTRICIDAD / REFLEJOS ============
            if (lw.Contains("atrapa") && lw.Contains("estrella")) return "AtrapaLaEstrella.html";
            if (lw.Contains("reflej") || (lw.Contains("click") && lw.Contains("rap"))) return "ClickRapido.html";
            if (lw.Contains("precisi")) return "PrecisionExtrema.html";
            if (lw.Contains("arrastr") || lw.Contains("clasif")) return "ArrastraYSuelta.html";
            if (lw.Contains("laberint")) return "LaberintoDigital.html";
            if (lw.Contains("trazad")) return "TrazadoDeFormas.html";
            if (lw.Contains("atrapa") && (lw.Contains("nmer") || lw.Contains("numer") || lw.Contains("númer"))) return "CatchNumber.html";
            if (lw.Contains("coordinaci")) return "LaberintoDigital.html";

            // ============ CREATIVIDAD (juegos reales) ============
            if (lw.Contains("mezcla") && lw.Contains("color")) return "MezclaDeColores.html";
            if (lw.Contains("rompecabezas") && lw.Contains("color")) return "RompecabezasDeColores.html";
            if (lw.Contains("figuras") && lw.Contains("geom")) return "FigurasGeometricas.html";
            if (lw.Contains("constructor") && lw.Contains("figur")) return "FigurasGeometricas.html";
            if (lw.Contains("constructor") && lw.Contains("mundo")) return "ConstructorDeMundos.html";
            if (lw.Contains("memorama") && lw.Contains("music")) return "MemoramaMusical.html";

            if (lw.Contains("patron")) return "QuizCreatividad.html?modo=patrones&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("teor") && lw.Contains("color")) return "QuizCreatividad.html?modo=teoria_color&nivel=" + ObtenerNivel(lw);

            // ============ MATEMÁTICAS ============
            if (lw.Contains("suma") && lw.Contains("resta") && (lw.Contains("medi") || lw.Contains("avanz")))
                return "QuizMatematicas.html?modo=suma_resta&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("suma") && lw.Contains("avanz")) return "QuizMatematicas.html?modo=suma&nivel=3";
            if (lw.Contains("resta") && lw.Contains("avanz")) return "QuizMatematicas.html?modo=resta&nivel=3";
            if (lw.Contains("suma")) return "QuizMatematicas.html?modo=suma&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("resta")) return "QuizMatematicas.html?modo=resta&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("multiplica")) return "QuizMatematicas.html?modo=multiplicacion&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("divisi")) return "QuizMatematicas.html?modo=division&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("problemas") && (lw.Contains("matem") || lw.Contains("razon")))
                return "QuizMatematicas.html?modo=problema&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("secuencias")) return "QuizMatematicas.html?modo=secuencia&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("rompecabezas") && lw.Contains("numer"))
                return "QuizMatematicas.html?modo=rompecabezas&nivel=" + ObtenerNivel(lw);

            // ============ LECTURA / LENGUAJE ============
            if (lw.Contains("vocales")) return "QuizLectura.html?modo=vocales&nivel=1";
            if (lw.Contains("completa") && lw.Contains("oraci"))
                return "QuizLectura.html?modo=completa&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("memorama") && lw.Contains("letra"))
                return "QuizLectura.html?modo=memorama_letras&nivel=1";
            if ((lw.Contains("sinonim") || lw.Contains("antonim")))
                return "QuizLectura.html?modo=sinonimos&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("gramatica") || lw.Contains("gramt"))
                return "QuizLectura.html?modo=gramatica&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("vocabulario"))
                return "QuizLectura.html?modo=vocabulario&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("comprensi") || lw.Contains("lectura"))
                return "QuizLectura.html?modo=comprension&nivel=" + ObtenerNivel(lw);

            // ============ CIENCIAS ============
            if (lw.Contains("laboratorio") && (lw.Contains("cuant") || lw.Contains("cuánt")))
                return "LaboratorioCuantico.html";
            if (lw.Contains("memorama") && lw.Contains("animal"))
                return "QuizCiencias.html?modo=memorama_animales&nivel=1";
            if (lw.Contains("cuerpo") && lw.Contains("humano"))
                return "QuizCiencias.html?modo=cuerpo&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("sistema") && lw.Contains("solar"))
                return "QuizCiencias.html?modo=sistemaSolar&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("planeta") && lw.Contains("tierra"))
                return "QuizCiencias.html?modo=tierra&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("estados") && lw.Contains("agua"))
                return "QuizCiencias.html?modo=estados_agua&nivel=1";
            if (lw.Contains("ecosistema"))
                return "QuizCiencias.html?modo=ecosistemas&nivel=" + ObtenerNivel(lw);

            // ============ SOCIO-EMOCIONAL ============
            if (lw.Contains("reconoce") && lw.Contains("emoci"))
                return "QuizSocioEmocional.html?modo=emociones&nivel=1";
            if (lw.Contains("que") && lw.Contains("haria"))
                return "QuizSocioEmocional.html?modo=que_harias&nivel=" + ObtenerNivel(lw);
            if (lw.Contains("saludar"))
                return "QuizSocioEmocional.html?modo=saludar&nivel=1";
            if (lw.Contains("pedir") && lw.Contains("ayuda"))
                return "QuizSocioEmocional.html?modo=pedir_ayuda&nivel=1";
            if (lw.Contains("emocion") && lw.Contains("music"))
                return "QuizSocioEmocional.html?modo=musica_emo&nivel=2";
            if (lw.Contains("conflict") || lw.Contains("resoluci"))
                return "QuizSocioEmocional.html?modo=conflictos&nivel=3";
            if (lw.Contains("empat"))
                return "QuizSocioEmocional.html?modo=empatia&nivel=" + ObtenerNivel(lw);

            return null;
        }

        private static int ObtenerNivel(string nombreLower)
        {
            if (nombreLower.Contains("avanz")) return 3;
            if (nombreLower.Contains("medi")) return 2;
            return 1;
        }

        private async void InicializarNavegadorConArchivo(string htmlFileWithQuery)
        {
            await Browser.EnsureCoreWebView2Async(null);
            string fileName = htmlFileWithQuery;
            string query = "";
            int qIdx = htmlFileWithQuery.IndexOf('?');
            if (qIdx >= 0)
            {
                fileName = htmlFileWithQuery.Substring(0, qIdx);
                query = htmlFileWithQuery.Substring(qIdx);
            }

            string filePath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "Games", fileName);
            if (!System.IO.File.Exists(filePath))
                filePath = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location)!, "Assets", "Games", fileName);

            string finalUri = new Uri(filePath).AbsoluteUri + query;
            Browser.CoreWebView2.Navigate(finalUri);
            Browser.CoreWebView2.WebMessageReceived += CoreWebView2_WebMessageReceived;

            // FIX 3: Handle WebView2 crashes and navigation failures
            Browser.CoreWebView2.ProcessFailed += (s, ev) =>
            {
                Dispatcher.Invoke(() =>
                {
                    Browser.Visibility = Visibility.Collapsed;
                    PanelErrorJuego.Visibility = Visibility.Visible;
                });
            };
            Browser.CoreWebView2.NavigationCompleted += (s, ev) =>
            {
                _inicioJuego = DateTime.Now;
                if (!ev.IsSuccess)
                {
                    Dispatcher.Invoke(() =>
                    {
                        Browser.Visibility = Visibility.Collapsed;
                        PanelErrorJuego.Visibility = Visibility.Visible;
                    });
                }
            };
        }

        private async void CoreWebView2_WebMessageReceived(object? sender, Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs e)
        {
            try
            {
                string json = e.TryGetWebMessageAsString();
                var doc = System.Text.Json.JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.TryGetProperty("tipo", out var tipoProp) && tipoProp.GetString() == "respuesta")
                {
                    bool correcto = root.GetProperty("correcto").GetBoolean();
                    await DatabaseHelper.ActualizarMasteryConceptosAsync(_usuario.Id, _actividad.Id, correcto);
                    
                    if (!correcto)
                    {
                        string conceptoName = _actividad.Nombre ?? "Tema de la actividad";
                        if (!_conceptosFallados.Contains(conceptoName))
                        {
                            _conceptosFallados.Add(conceptoName);
                        }
                    }

                    // Sincronizar dinámicamente el progreso y los aciertos en el minijuego
                    if (root.TryGetProperty("total", out var totalProp))
                    {
                        _totalPreguntas = totalProp.GetInt32();
                    }

                    if (root.TryGetProperty("preguntaIdx", out var idxProp))
                    {
                        _preguntaActual = idxProp.GetInt32() + 1;
                    }
                    else if (root.TryGetProperty("index", out var indexProp))
                    {
                        _preguntaActual = indexProp.GetInt32() + 1;
                    }
                    else
                    {
                        _preguntaActual++;
                    }

                    if (correcto)
                    {
                        _correctas++;
                    }

                    Dispatcher.Invoke(() => UpdateProgressBar());
                }
                else if (root.TryGetProperty("score", out var scoreProp))
                {
                    int score = scoreProp.GetInt32();
                    _correctas = (int)Math.Round((score / 100.0) * _totalPreguntas);
                    Dispatcher.Invoke(() => FinalizarActividad());
                }
            }
            catch { }
        }

        private void UpdateProgressBar()
        {
            double pct = _preguntaActual / (double)_totalPreguntas;
            var parent = BarProgreso.Parent as Border;
            double maxW = parent?.ActualWidth > 0 ? parent.ActualWidth : 600;
            var anim = new DoubleAnimation(Math.Max(4, pct * maxW), TimeSpan.FromMilliseconds(400))
            { EasingFunction = new QuadraticEase() };
            BarProgreso.BeginAnimation(WidthProperty, anim);
            TxtProgreso.Text = $"Pregunta {Math.Min(_preguntaActual + 1, _totalPreguntas)} de {_totalPreguntas}";
            TxtCorrectasCount.Text = _correctas.ToString();
        }

        private async Task GenerarPreguntasAsync()
        {
            var rnd = new Random();
            _preguntas.Clear();
            
            try
            {
                var conceptosIds = await DatabaseHelper.GetConceptosPorActividadAsync(_actividad.Id);
                if (conceptosIds != null && conceptosIds.Count > 0)
                {
                    var dbPreguntas = await DatabaseHelper.GetPreguntasPorConceptoAsync(_usuario.Id, conceptosIds, _totalPreguntas);
                    if (dbPreguntas != null && dbPreguntas.Count > 0)
                    {
                        var conceptosMap = await DatabaseHelper.GetConceptosMapAsync();
                        foreach (var q in dbPreguntas)
                        {
                            var opciones = new List<string> { q.OpcionCorrecta, q.OpcionB, q.OpcionC, q.OpcionD }
                                .Where(x => !string.IsNullOrEmpty(x))
                                .OrderBy(_ => rnd.Next())
                                .ToList();
                                
                            _preguntas.Add(new PreguntaGenerada
                            {
                                IdPregunta = q.IdPregunta,
                                Texto = q.Texto,
                                Opciones = opciones,
                                RespuestaCorrecta = q.OpcionCorrecta,
                                Explicacion = q.Explicacion ?? "",
                                Concepto = conceptosMap.TryGetValue(q.IdConcepto, out var name) ? name : (_actividad.Nombre ?? ""),
                                Nivel = q.Nivel
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Error cargando preguntas de la BD: " + ex.Message);
            }

            int cargadasDeDb = _preguntas.Count;

            if (cargadasDeDb < _totalPreguntas)
            {
                string nombreLower = (_actividad.Nombre ?? "").ToLower();
                string area = (_actividad.Area ?? "").ToLower();
                int maxIntentos = 50;

                for (int i = cargadasDeDb; i < _totalPreguntas; i++)
                {
                    PreguntaGenerada p = null!;
                    bool esUnica = false;
                    int intentos = 0;

                    while (!esUnica && intentos < maxIntentos)
                    {
                        intentos++;
                        if (nombreLower.Contains("divisi")) { p = GenerarDivision(rnd); p.Concepto = "División básica"; }
                        else if (nombreLower.Contains("problema")) { p = GenerarProblemaMatematico(rnd); p.Concepto = "Resolución de problemas"; }
                        else if (nombreLower.Contains("gram")) { p = GenerarGramatica(rnd); p.Concepto = "Gramática"; }
                        else if (nombreLower.Contains("vocabulario")) { p = GenerarVocabularioAvanzado(rnd); p.Concepto = "Vocabulario"; }
                        else if (nombreLower.Contains("sistema solar")) { p = GenerarSistemaSolar(rnd); p.Concepto = "El sistema solar"; }
                        else if (nombreLower.Contains("ecosistema")) { p = GenerarEcosistemas(rnd); p.Concepto = "Animales y hábitats"; }
                        else if (nombreLower.Contains("cuerpo humano avanzado") || nombreLower.Contains("organo")) { p = GenerarCuerpoHumanoAvanzado(rnd); p.Concepto = "Cuerpo humano"; }
                        else if (nombreLower.Contains("patron")) { p = GenerarPatronesAvanzados(rnd); p.Concepto = "Reconocimiento de patrones visuales"; }
                        else if (nombreLower.Contains("teoria") && nombreLower.Contains("color")) { p = GenerarTeoriaColor(rnd); p.Concepto = "Colores primarios"; }
                        else if (nombreLower.Contains("resoluci") || nombreLower.Contains("conflicto")) { p = GenerarResolucionConflictos(rnd); p.Concepto = "Habilidades sociales"; }
                        else if (nombreLower.Contains("empat")) { p = GenerarEmpatiaAvanzada(rnd); p.Concepto = "Empatía"; }
                        else if (nombreLower.Contains("suma") && !nombreLower.Contains("resta")) { p = GenerarSuma(rnd); p.Concepto = "Suma básica"; }
                        else if (nombreLower.Contains("resta") && !nombreLower.Contains("suma")) { p = GenerarResta(rnd); p.Concepto = "Resta básica"; }
                        else if (nombreLower.Contains("suma y resta") || (nombreLower.Contains("suma") && nombreLower.Contains("resta"))) 
                        { 
                            p = rnd.Next(2) == 0 ? GenerarSuma(rnd) : GenerarResta(rnd); 
                            p.Concepto = p.Texto.Contains("+") ? "Suma básica" : "Resta básica";
                        }
                        else if (nombreLower.Contains("multiplica")) { p = GenerarMultiplicacion(rnd); p.Concepto = "Multiplicación inicial"; }
                        else if (area.Contains("matem")) 
                        { 
                            p = rnd.Next(2) == 0 ? GenerarSuma(rnd) : GenerarResta(rnd); 
                            p.Concepto = p.Texto.Contains("+") ? "Suma básica" : "Resta básica";
                        }
                        else if (area.Contains("lectura")) { p = GenerarLectura(rnd); p.Concepto = "Fluidez lectora"; }
                        else if (area.Contains("ciencia")) { p = GenerarCiencias(rnd); p.Concepto = "Seres vivos"; }
                        else if (area.Contains("creatividad")) { p = GenerarCreatividad(rnd); p.Concepto = "Creatividad"; }
                        else if (area.Contains("socio") || area.Contains("emocional")) { p = GenerarSocioEmocional(rnd); p.Concepto = "Identificación de emociones"; }
                        else if (area.Contains("motricidad")) { p = GenerarMotricidad(rnd); p.Concepto = "Motricidad fina"; }
                        else { p = GenerarSuma(rnd); p.Concepto = "Suma básica"; }

                        if (!_preguntasVistasHoy.Contains(p.Texto) && !_preguntas.Any(x => x.Texto == p.Texto))
                        {
                            esUnica = true;
                        }
                    }

                    _preguntasVistasHoy.Add(p.Texto);
                    _preguntas.Add(p);
                }
            }

            foreach (var q in _preguntas)
            {
                if (q.IdPregunta > 0)
                {
                    await DatabaseHelper.MarcarPreguntaVistaAsync(_usuario.Id, q.IdPregunta);
                }
            }
        }

        private PreguntaGenerada GenerarSuma(Random rnd)
        {
            int maxVal = _nivelDificultad.Contains("dif") ? 100 : (_nivelDificultad.Contains("medio") ? 50 : 20);
            int a = rnd.Next(1, maxVal), b = rnd.Next(1, maxVal);
            int correcta = a + b;
            var opciones = new HashSet<int> { correcta };
            while (opciones.Count < 4) opciones.Add(rnd.Next(Math.Max(0, correcta - 8), correcta + 9));
            return new PreguntaGenerada
            {
                Texto = $"Cuanto es {a} + {b}?",
                Opciones = opciones.OrderBy(_ => rnd.Next()).Select(x => x.ToString()).ToList(),
                RespuestaCorrecta = correcta.ToString()
            };
        }

        private PreguntaGenerada GenerarResta(Random rnd)
        {
            int maxVal = _nivelDificultad.Contains("dif") ? 100 : (_nivelDificultad.Contains("medio") ? 50 : 25);
            int a = rnd.Next(5, maxVal), b = rnd.Next(1, a);
            int correcta = a - b;
            var opciones = new HashSet<int> { correcta };
            while (opciones.Count < 4) opciones.Add(rnd.Next(Math.Max(0, correcta - 6), correcta + 7));
            return new PreguntaGenerada
            {
                Texto = $"Cuanto es {a} - {b}?",
                Opciones = opciones.OrderBy(_ => rnd.Next()).Select(x => x.ToString()).ToList(),
                RespuestaCorrecta = correcta.ToString()
            };
        }

        private PreguntaGenerada GenerarMultiplicacion(Random rnd)
        {
            int maxA = _nivelDificultad.Contains("dif") ? 13 : (_nivelDificultad.Contains("medio") ? 11 : 10);
            int a = rnd.Next(2, maxA), b = rnd.Next(2, maxA);
            int correcta = a * b;
            var opciones = new HashSet<int> { correcta };
            while (opciones.Count < 4) opciones.Add(rnd.Next(Math.Max(1, correcta - 10), correcta + 11));
            return new PreguntaGenerada
            {
                Texto = $"Cuanto es {a} x {b}?",
                Opciones = opciones.OrderBy(_ => rnd.Next()).Select(x => x.ToString()).ToList(),
                RespuestaCorrecta = correcta.ToString()
            };
        }

        private PreguntaGenerada GenerarLectura(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Cual es una vocal?", "A", new[] { "B", "C", "D" }),
                ("Que letra viene despues de la B?", "C", new[] { "A", "D", "E" }),
                ("Completa: El gato ___ en el tejado", "esta", new[] { "come", "azul", "rojo" }),
                ("Cual es el plural de 'flor'?", "Flores", new[] { "Flors", "Floros", "Floris" }),
                ("Que es un sinonimo de 'feliz'?", "Contento", new[] { "Triste", "Enojado", "Cansado" }),
                ("Antonimo de 'rapido'?", "Lento", new[] { "Fuerte", "Veloz", "Alto" }),
                ("Que signo finaliza una oracion normal?", "Punto", new[] { "Coma", "Interrogacion", "Exclamacion" }),
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarCiencias(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Cual es el planeta mas cercano al sol?", "Mercurio", new[] { "Venus", "Tierra", "Marte" }),
                ("En que estado esta el hielo?", "Solido", new[] { "Liquido", "Gaseoso", "Plasma" }),
                ("Que organo bombea la sangre?", "Corazon", new[] { "Pulmon", "Cerebro", "Higado" }),
                ("Cuantas patas tiene una arana?", "8", new[] { "6", "4", "10" }),
                ("Que animal es mamifero?", "Delfin", new[] { "Tiburon", "Cocodrilo", "Rana" }),
                ("Que gas respiramos para vivir?", "Oxigeno", new[] { "Helio", "Carbono", "Nitrogeno" }),
                ("De que esta hecho el 70% de la Tierra?", "Agua", new[] { "Tierra", "Fuego", "Rocas" }),
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarCreatividad(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Que color se forma al mezclar rojo y amarillo?", "Naranja", new[] { "Verde", "Morado", "Rosa" }),
                ("Cuantos lados tiene un triangulo?", "3", new[] { "4", "5", "6" }),
                ("Que colores tiene el arcoiris primero?", "Rojo", new[] { "Azul", "Verde", "Violeta" }),
                ("Que instrumento tiene teclas blancas y negras?", "Piano", new[] { "Guitarra", "Tambor", "Flauta" }),
                ("Que figura tiene 4 lados iguales?", "Cuadrado", new[] { "Triangulo", "Circulo", "Pentagono" }),
                ("Color que se hace con azul y rojo?", "Morado", new[] { "Verde", "Gris", "Naranja" }),
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarSocioEmocional(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Si un amigo esta triste, que debes hacer?", "Consolarlo", new[] { "Ignorarlo", "Reirte", "Gritarle" }),
                ("Que emocion sientes cuando recibes un regalo?", "Alegria", new[] { "Tristeza", "Enojo", "Miedo" }),
                ("Como pides algo prestado?", "Por favor", new[] { "Gritando", "Quitandolo", "Llorando" }),
                ("Si te equivocas, que debes decir?", "Perdon", new[] { "Nada", "Es tu culpa", "No importa" }),
                ("Que haces cuando alguien te ayuda?", "Dar las gracias", new[] { "Ignorarlo", "Irte", "Quejarte" }),
                ("Como te sientes si pierdes tu juguete?", "Triste", new[] { "Feliz", "Aburrido", "Contento" }),
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarMotricidad(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Con que mano escribes normalmente?", "Derecha", new[] { "Pie", "Cabeza", "Codo" }),
                ("Que parte del cuerpo usas para caminar?", "Piernas", new[] { "Brazos", "Cabeza", "Manos" }),
                ("Que actividad mejora la coordinacion?", "Saltar la cuerda", new[] { "Dormir", "Leer", "Sentarse" }),
                ("Que necesitas para recortar papel?", "Tijeras", new[] { "Pincel", "Lapiz", "Goma" }),
                ("Que dedo es el mas peque?", "Menique", new[] { "Pulgar", "Indice", "Medio" }),
                ("Que usas para patear un balon?", "Pie", new[] { "Mano", "Oreja", "Nariz" }),
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private void MostrarPregunta()
        {
            if (_preguntaActual >= _totalPreguntas)
            {
                FinalizarActividad();
                return;
            }
            ExplicacionBorder.Visibility = Visibility.Collapsed;
            TxtFeedbackEmoji.Text = "";
            UpdateProgressBar();

            var p = _preguntas[_preguntaActual];
            TxtPreguntaNum.Text = $"Pregunta {_preguntaActual + 1} de {_totalPreguntas}";
            TxtPregunta.Text = p.Texto;

            PanelOpciones.Children.Clear();
            string[] bgColors = { "#7078E0", "#85C1E9", "#E388B2", "#B1D494" };
            string[] labels = { "A", "B", "C", "D" };
            int ci = 0;
            foreach (var opcion in p.Opciones)
            {
                string bgColor = bgColors[ci % bgColors.Length];
                string label = labels[ci % labels.Length];
                ci++;

                var border = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgColor)),
                    Margin = new Thickness(4),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    Height = 56
                };

                var sp = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                sp.Children.Add(new Border
                {
                    Width = 30, Height = 30, CornerRadius = new CornerRadius(15),
                    Background = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
                    Margin = new Thickness(0, 0, 10, 0),
                    Child = new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeights.Bold,
                        Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center }
                });

                sp.Children.Add(new TextBlock
                {
                    Text = opcion, FontSize = 18, FontWeight = FontWeights.Bold,
                    Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center
                });

                border.Child = sp;
                border.Tag = opcion;
                border.MouseLeftButtonUp += BtnOpcion_Click;
                PanelOpciones.Children.Add(border);
            }
        }

        private async void BtnOpcion_Click(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is Border border)
            {
                string seleccion = border.Tag?.ToString() ?? "";
                var q = _preguntas[_preguntaActual];
                string correcta = q.RespuestaCorrecta;

                foreach (Border b in PanelOpciones.Children)
                {
                    b.IsHitTestVisible = false;
                    if (b.Tag?.ToString() == correcta)
                        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
                    else if (b == border && seleccion != correcta)
                        b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));
                }

                if (seleccion == correcta)
                {
                    _correctas++;
                    TxtCorrectasCount.Text = _correctas.ToString();
                    TxtFeedbackEmoji.Text = "Correcto!";
                    TxtFeedbackEmoji.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#27AE60"));
                    
                    _fallosConsecutivos = 0;

                    await System.Threading.Tasks.Task.Delay(1000);
                    _preguntaActual++;
                    MostrarPregunta();
                }
                else
                {
                    TxtFeedbackEmoji.Text = "Sigue intentando!";
                    TxtFeedbackEmoji.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));
                    
                    _fallosConsecutivos++;

                    if (!string.IsNullOrEmpty(q.Concepto) && !_conceptosFallados.Contains(q.Concepto))
                    {
                        _conceptosFallados.Add(q.Concepto);
                    }

                    if (!string.IsNullOrEmpty(q.Explicacion))
                    {
                        TxtExplicacion.Text = q.Explicacion;
                        ExplicacionBorder.Visibility = Visibility.Visible;
                    }

                    // FIX 10: After 3 consecutive failures, silently lower difficulty
                    if (_fallosConsecutivos >= 3)
                    {
                        await RegenerarPreguntasNivel1Async();
                    }

                    if (_esTarea)
                    {
                        await System.Threading.Tasks.Task.Delay(string.IsNullOrEmpty(q.Explicacion) ? 1000 : 2500);
                        foreach (Border b in PanelOpciones.Children)
                        {
                            if (b.Tag?.ToString() != correcta && b != border) 
                            {
                                b.IsHitTestVisible = true;
                            }
                        }
                        border.IsHitTestVisible = false;
                        border.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E74C3C"));
                        int ci = 0;
                        string[] bgColors = { "#7078E0", "#85C1E9", "#E388B2", "#B1D494" };
                        foreach (Border b in PanelOpciones.Children)
                        {
                            if (b != border) 
                            {
                                b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(bgColors[ci % bgColors.Length]));
                                b.IsHitTestVisible = true;
                            }
                            ci++;
                        }
                    }
                    else
                    {
                        await System.Threading.Tasks.Task.Delay(string.IsNullOrEmpty(q.Explicacion) ? 1000 : 2500);
                        _preguntaActual++;
                        MostrarPregunta();
                    }
                }
            }
        }

        private async void FinalizarActividad()
        {
            int puntaje = (_correctas * 100) / Math.Max(_totalPreguntas, 1);
            int tiempoUsado = (int)(DateTime.Now - _inicio).TotalSeconds;
            int tiempoEfectivo = _inicioJuego.HasValue
                ? (int)(DateTime.Now - _inicioJuego.Value).TotalSeconds
                : tiempoUsado;

            try
            {
                int puntosGanados = await DatabaseHelper.CompletarActividadAsync(_usuario.Id, _actividad.Id, puntaje, tiempoUsado);
                await DatabaseHelper.AvanzarMisionesAsync(_usuario.Id, _actividad.Tipo ?? "", puntosGanados);

                double habilidadDelta = 0;
                try
                {
                    if (_actividad.IdArea > 0)
                    {
                        habilidadDelta = await DatabaseHelper.AjustarHabilidadAsync(
                            _usuario.Id, _actividad.IdArea, puntaje, _actividad.Nivel ?? "Principiante");
                    }
                    bool correcto = puntaje >= 70;
                    await DatabaseHelper.ActualizarMasteryConceptosAsync(_usuario.Id, _actividad.Id, correcto);
                }
                catch { }

                bool esPremium = _usuario.Plan == "Premium" && _usuario.Pagado;
                int bonoPremium = 0;
                if (esPremium && puntosGanados > 0)
                {
                    bonoPremium = (int)(puntosGanados * 0.5);
                    await DatabaseHelper.AplicarBonoPremiumAsync(_usuario.Id, bonoPremium);
                }

                if (DateTime.Now.Hour >= 20 || DateTime.Now.Hour <= 4)
                {
                    await DatabaseHelper.OtorgarLogroSecretoAsync(_usuario.Id, "Búho Nocturno");
                }
                
                int threshold = _inicioJuego.HasValue ? 30 : 15;
                if (tiempoEfectivo < threshold && puntaje >= 80)
                {
                    await DatabaseHelper.OtorgarLogroSecretoAsync(_usuario.Id, "Rayo McQueen");
                }

                PanelPregunta.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Collapsed;
                PanelResultado.Visibility = Visibility.Visible;

                if (_conceptosFallados.Count > 0)
                {
                    LstConceptosFallados.ItemsSource = _conceptosFallados.Distinct().ToList();
                    PanelConceptosFallados.Visibility = Visibility.Visible;
                }
                else
                {
                    PanelConceptosFallados.Visibility = Visibility.Collapsed;
                }

                if (puntaje >= 80)
                {
                    PanelResultado.Background = new SolidColorBrush(Color.FromRgb(240, 255, 240));
                    TxtResultadoIcono.Text = "🌟";
                    TxtResultadoTitulo.Text = "¡Excelente trabajo!";
                    TxtCelebracion.Text = "🎉 ¡FELICIDADES! 🎉";
                    Confetti?.Burst(30);
                }
                else if (puntaje >= 50)
                {
                    PanelResultado.Background = new SolidColorBrush(Color.FromRgb(255, 255, 240));
                    TxtResultadoIcono.Text = "👏";
                    TxtResultadoTitulo.Text = "¡Buen trabajo!";
                    TxtCelebracion.Text = "⭐ ¡Sigue así! ⭐";
                }
                else
                {
                    PanelResultado.Background = new SolidColorBrush(Color.FromRgb(255, 245, 240));
                    TxtResultadoIcono.Text = "💪";
                    TxtResultadoTitulo.Text = "¡Sigue practicando!";
                    TxtCelebracion.Text = "🌈 ¡Tú puedes! 🌈";
                }

                TxtResultadoDetalle.Text = $"Respondiste {_correctas} de {_totalPreguntas} correctamente";

                if (habilidadDelta >= 0.1)
                {
                    TxtCelebracion.Text = "⚡ ¡SUBISTE DE NIVEL! ¡Desbloqueaste actividades más desafiantes!";
                }
                else if (habilidadDelta <= -0.1)
                {
                    TxtCelebracion.Text = "💪 Vamos a practicar con ejercicios más fáciles para reforzar lo aprendido.";
                }
                string puntosTexto = $"+{puntosGanados} ⭐ de {_actividad.PuntosBase} posibles";
                if (bonoPremium > 0)
                {
                    puntosTexto += $"\n💎 ¡Bono Premium: +{bonoPremium} ⭐ extra!";
                }
                TxtResultadoPuntos.Text = puntosTexto;
                TxtResultadoPuntaje.Text = $"{puntaje}% puntaje";

                var fadeIn = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500));
                PanelResultado.BeginAnimation(OpacityProperty, fadeIn);

                bool puedeReintentar = _usuario.Plan != null && 
                    (_usuario.Plan.Contains("Premium") || _usuario.Plan.Contains("Becado"));
                BtnReintentar.Visibility = puedeReintentar ? Visibility.Visible : Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                LuminaDialog.Error($"Error al guardar: {ex.Message}");
            }
        }

        private void BtnVolver_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        // FIX 3: Reintentar minijuego
        private void BtnReintentarJuego_Click(object sender, RoutedEventArgs e)
        {
            PanelErrorJuego.Visibility = Visibility.Collapsed;
            Browser.Visibility = Visibility.Visible;
            string? gameFile = GetMinigameFile(_actividad.Nombre ?? "");
            if (gameFile != null)
                InicializarNavegadorConArchivo(gameFile);
        }

        /// <summary>FIX 8: Adapts the explanation panel colors to light/dark theme.</summary>
        private void ApplyExplicacionTheme()
        {
            var t = ThemeManager.Current;
            bool isDark = !t.ContentIsLight;
            if (isDark)
            {
                ExplicacionBorder.Background = new SolidColorBrush(Color.FromRgb(0x3A, 0x30, 0x10));
                ExplicacionBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0x6B, 0x5A, 0x20));
                TxtExplicacion.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xE0, 0x80));
            }
            else
            {
                ExplicacionBorder.Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF9, 0xE6));
                ExplicacionBorder.BorderBrush = new SolidColorBrush(Color.FromRgb(0xFF, 0xE3, 0xB0));
                TxtExplicacion.Foreground = new SolidColorBrush(Color.FromRgb(0x5B, 0x3A, 0x00));
            }
        }

        /// <summary>FIX 9: Returns learning objectives text based on the activity area/type.</summary>
        private static string ObtenerObjetivoActividad(Actividad act)
        {
            string area = (act.Area ?? "").ToLower();
            string nombre = (act.Nombre ?? "").ToLower();
            if (area.Contains("matem"))
                return "Hoy practicarás operaciones matemáticas.\nReforzarás tu lógica y resolución de problemas. 🧮";
            if (area.Contains("lectu") || nombre.Contains("gram") || nombre.Contains("vocab") || nombre.Contains("fluid"))
                return "Hoy mejorarás tu lectura y comprensión.\nReforzarás vocabulario y gramática. 📖";
            if (area.Contains("cienc"))
                return "Hoy explorarás el mundo de las ciencias.\nDescubrirás cómo funciona la naturaleza. 🔬";
            if (area.Contains("creat"))
                return "Hoy ejercitarás tu creatividad.\nDesarrollarás tu imaginación y expresión artística. 🎨";
            if (area.Contains("socio") || area.Contains("emoci"))
                return "Hoy trabajarás habilidades socioemocionales.\nAprenderás a comprender y expresar emociones. 💝";
            if (area.Contains("motric"))
                return "Hoy practicarás coordinación y motricidad fina.\nMejorarás la precisión de tus movimientos. ✋";
            return "Hoy aprenderás algo nuevo y divertido.\n¡Da lo mejor de ti! 🌟";
        }

        // FIX 10: After 3 consecutive failures, silently lower difficulty
        private async System.Threading.Tasks.Task RegenerarPreguntasNivel1Async()
        {
            var rnd = new Random();
            for (int i = _preguntaActual + 1; i < _preguntas.Count; i++)
            {
                if (_preguntas[i].Nivel == 2)
                {
                    var conceptoName = _preguntas[i].Concepto;
                    var conceptosMap = await DatabaseHelper.GetConceptosMapAsync();
                    int conceptoId = 0;
                    foreach (var kvp in conceptosMap)
                    {
                        if (kvp.Value == conceptoName)
                        {
                            conceptoId = kvp.Key;
                            break;
                        }
                    }

                    PreguntaGenerada? newQ = null;
                    if (conceptoId > 0)
                    {
                        var dbPreguntas = await DatabaseHelper.GetPreguntasPorConceptoAsync(_usuario.Id, new List<int> { conceptoId }, 20);
                        var level1Q = dbPreguntas?.FirstOrDefault(q => q.Nivel == 1 && !_preguntasVistasHoy.Contains(q.Texto) && !_preguntas.Any(x => x.Texto == q.Texto));
                        if (level1Q != null)
                        {
                            var opciones = new List<string> { level1Q.OpcionCorrecta, level1Q.OpcionB, level1Q.OpcionC, level1Q.OpcionD }
                                .Where(x => !string.IsNullOrEmpty(x))
                                .OrderBy(_ => rnd.Next())
                                .ToList();
                            newQ = new PreguntaGenerada
                            {
                                IdPregunta = level1Q.IdPregunta,
                                Texto = level1Q.Texto,
                                Opciones = opciones,
                                RespuestaCorrecta = level1Q.OpcionCorrecta,
                                Explicacion = level1Q.Explicacion ?? "",
                                Concepto = conceptoName,
                                Nivel = 1
                            };
                            await DatabaseHelper.MarcarPreguntaVistaAsync(_usuario.Id, level1Q.IdPregunta);
                        }
                    }

                    if (newQ == null)
                    {
                        newQ = GenerarPreguntaFallbackPorConcepto(conceptoName, rnd);
                        newQ.Nivel = 1;
                    }

                    _preguntas[i] = newQ;
                }
            }
        }

        private PreguntaGenerada GenerarPreguntaFallbackPorConcepto(string concepto, Random rnd)
        {
            string c = (concepto ?? "").ToLower();
            PreguntaGenerada p;
            if (c.Contains("suma")) p = GenerarSuma(rnd);
            else if (c.Contains("resta")) p = GenerarResta(rnd);
            else if (c.Contains("multiplica")) p = GenerarMultiplicacion(rnd);
            else if (c.Contains("divisi")) p = GenerarDivision(rnd);
            else if (c.Contains("problema")) p = GenerarProblemaMatematico(rnd);
            else if (c.Contains("gram")) p = GenerarGramatica(rnd);
            else if (c.Contains("vocabulario")) p = GenerarVocabularioAvanzado(rnd);
            else if (c.Contains("solar")) p = GenerarSistemaSolar(rnd);
            else if (c.Contains("ecosistema") || c.Contains("animal") || c.Contains("habit")) p = GenerarEcosistemas(rnd);
            else if (c.Contains("cuerpo") || c.Contains("organo")) p = GenerarCuerpoHumanoAvanzado(rnd);
            else if (c.Contains("patron")) p = GenerarPatronesAvanzados(rnd);
            else if (c.Contains("color")) p = GenerarTeoriaColor(rnd);
            else if (c.Contains("conflict") || c.Contains("social")) p = GenerarResolucionConflictos(rnd);
            else if (c.Contains("empat")) p = GenerarEmpatiaAvanzada(rnd);
            else if (c.Contains("lector") || c.Contains("fluidez")) p = GenerarLectura(rnd);
            else if (c.Contains("vivo") || c.Contains("cienc")) p = GenerarCiencias(rnd);
            else if (c.Contains("creat")) p = GenerarCreatividad(rnd);
            else if (c.Contains("emocion")) p = GenerarSocioEmocional(rnd);
            else if (c.Contains("motric")) p = GenerarMotricidad(rnd);
            else p = GenerarSuma(rnd);

            p.Concepto = concepto ?? "";
            p.Nivel = 1;
            return p;
        }

        private async void BtnReintentar_Click(object sender, RoutedEventArgs e)
        {
            _preguntaActual = 0;
            _correctas = 0;
            _preguntas.Clear();
            _conceptosFallados.Clear();
            _fallosConsecutivos = 0;
            PanelConceptosFallados.Visibility = Visibility.Collapsed;
            _inicio = DateTime.Now;
            _tiempoRestante = _actividad.TiempoSegundos ?? 90;
            TxtTimer.Text = _tiempoRestante.ToString();
            TxtTimer.Foreground = new SolidColorBrush(Colors.DarkSlateGray);
            TimerBorder.Background = Brushes.White;
            TxtCorrectasCount.Text = "0";

            PanelResultado.Visibility = Visibility.Collapsed;

            string? gameFile = GetMinigameFile(_actividad.Nombre ?? "");
            if (gameFile != null)
            {
                PanelPregunta.Visibility = Visibility.Collapsed;
                Browser.Visibility = Visibility.Visible;
                TxtProgreso.Text = "Minijuego en curso";
                TxtTimer.Text = "--";
                InicializarNavegadorConArchivo(gameFile);
            }
            else
            {
                Browser.Visibility = Visibility.Collapsed;
                PanelPregunta.Visibility = Visibility.Visible;
                await GenerarPreguntasAsync();
                MostrarPregunta();
                _timer.Start();
            }
        }

        private PreguntaGenerada GenerarDivision(Random rnd)
        {
            int b = rnd.Next(2, 10), a = b * rnd.Next(2, 10);
            int correcta = a / b;
            var opciones = new HashSet<int> { correcta };
            while (opciones.Count < 4) opciones.Add(rnd.Next(Math.Max(1, correcta - 5), correcta + 6));
            return new PreguntaGenerada { Texto = $"Cuanto es {a} ÷ {b}?", Opciones = opciones.OrderBy(_ => rnd.Next()).Select(x => x.ToString()).ToList(), RespuestaCorrecta = correcta.ToString() };
        }

        private PreguntaGenerada GenerarProblemaMatematico(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Si tienes 15 manzanas y regalas 7, cuantas te quedan?", "8", new[] { "7", "9", "6" }),
                ("Maria tiene 3 cajas con 4 galletas cada una. Cuantas galletas tiene?", "12", new[] { "7", "10", "14" }),
                ("Un tren lleva 25 pasajeros y suben 13 mas. Cuantos hay ahora?", "38", new[] { "35", "40", "12" }),
                ("Pedro tiene 50 monedas y gasta 18. Cuantas le quedan?", "32", new[] { "28", "38", "22" }),
                ("Si 6 ninos tienen 5 lapices cada uno, cuantos lapices hay?", "30", new[] { "25", "35", "11" }),
                ("Ana compra 3 libros de $12 cada uno. Cuanto paga?", "36", new[] { "15", "24", "42" }),
                ("Hay 48 alumnos en 6 filas iguales. Cuantos por fila?", "8", new[] { "6", "7", "9" }),
            };
            var p = pregs[rnd.Next(pregs.Count)];
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarGramatica(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("En 'El gato come pescado', cual es el sujeto?", "El gato", new[] { "come", "pescado", "El" }),
                ("Cual es el verbo en 'Maria corre rapido'?", "corre", new[] { "Maria", "rapido", "corre rapido" }),
                ("El adjetivo en 'La casa grande' es:", "grande", new[] { "La", "casa", "La casa" }),
                ("Que tipo de palabra es 'rapidamente'?", "Adverbio", new[] { "Verbo", "Sustantivo", "Adjetivo" }),
                ("Cual es el predicado en 'Los ninos juegan en el parque'?", "juegan en el parque", new[] { "Los ninos", "en el parque", "juegan" }),
                ("Que signo va al final de una pregunta?", "?", new[] { "!", ".", "," }),
                ("El plural de 'lapiz' es:", "Lapices", new[] { "Lapizs", "Lapizes", "Lapize" }),
                ("Sujeto en 'El perro ladra'?", "El perro", new[] { "ladra", "El", "perro ladra" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarVocabularioAvanzado(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Que significa 'efimero'?", "Que dura poco", new[] { "Muy grande", "Muy rapido", "Muy fuerte" }),
                ("El antonimo de 'valiente' es:", "Cobarde", new[] { "Fuerte", "Alto", "Rapido" }),
                ("Que significa 'benevolente'?", "Bondadoso", new[] { "Malvado", "Triste", "Cansado" }),
                ("Sinonimo de 'hermoso':", "Bello", new[] { "Feo", "Oscuro", "Viejo" }),
                ("Que significa 'perspicaz'?", "Astuto e inteligente", new[] { "Lento", "Distraido", "Debil" }),
                ("Antonimo de 'abundante':", "Escaso", new[] { "Grande", "Dulce", "Nuevo" }),
                ("Que es una 'fabula'?", "Cuento con moraleja", new[] { "Un poema", "Una cancion", "Un dibujo" }),
                ("Que significa 'opaco'?", "No deja pasar la luz", new[] { "Brillante", "Transparente", "Suave" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarSistemaSolar(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Cual es el planeta mas grande?", "Jupiter", new[] { "Saturno", "Tierra", "Marte" }),
                ("Que planeta tiene anillos visibles?", "Saturno", new[] { "Marte", "Venus", "Tierra" }),
                ("Cuantos planetas tiene el sistema solar?", "8", new[] { "7", "9", "10" }),
                ("Que planeta es conocido como el planeta rojo?", "Marte", new[] { "Venus", "Jupiter", "Mercurio" }),
                ("Cual es el planeta mas pequeno?", "Mercurio", new[] { "Marte", "Pluton", "Venus" }),
                ("Que estrella esta en el centro del sistema solar?", "El Sol", new[] { "La Luna", "Sirio", "Alpha" }),
                ("Que planeta esta mas lejos del sol?", "Neptuno", new[] { "Urano", "Pluton", "Saturno" }),
                ("Que planeta tiene la mancha roja?", "Jupiter", new[] { "Marte", "Venus", "Saturno" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarEcosistemas(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Que es un ecosistema?", "Seres vivos y su ambiente", new[] { "Solo animales", "Solo plantas", "Solo agua" }),
                ("Donde viven los peces?", "Ecosistema acuatico", new[] { "Desierto", "Tundra", "Selva" }),
                ("Que animales viven en el desierto?", "Camellos", new[] { "Pingüinos", "Ballenas", "Monos" }),
                ("Que es la fotosintesis?", "Plantas hacen su alimento", new[] { "Animales comen", "Llueve mucho", "Sale el sol" }),
                ("Cual es el ecosistema mas frio?", "Tundra", new[] { "Selva", "Sabana", "Desierto" }),
                ("Que es un herbivoro?", "Come solo plantas", new[] { "Come carne", "Come todo", "No come" }),
                ("Que ecosistema tiene mas biodiversidad?", "Selva tropical", new[] { "Desierto", "Tundra", "Oceano profundo" }),
                ("Que es un carnivoro?", "Come carne", new[] { "Come plantas", "Come tierra", "Come dulces" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarCuerpoHumanoAvanzado(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Que organo filtra la sangre?", "Rinones", new[] { "Pulmon", "Estomago", "Cerebro" }),
                ("Cuantos huesos tiene un adulto?", "206", new[] { "150", "300", "100" }),
                ("Que sistema transporta la sangre?", "Circulatorio", new[] { "Digestivo", "Nervioso", "Respiratorio" }),
                ("Donde se produce la insulina?", "Pancreas", new[] { "Higado", "Corazon", "Cerebro" }),
                ("Que organo controla el equilibrio?", "Oido interno", new[] { "Ojos", "Pies", "Manos" }),
                ("Cual es el musculo mas grande?", "Gluteo mayor", new[] { "Biceps", "Corazon", "Abdominales" }),
                ("Que hacen los globulos blancos?", "Defienden de infecciones", new[] { "Llevan oxigeno", "Dan color", "Digieren comida" }),
                ("Que organo controla el cuerpo?", "Cerebro", new[] { "Corazon", "Higado", "Estomago" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarPatronesAvanzados(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Que sigue: 2, 4, 8, 16, ...?", "32", new[] { "20", "24", "30" }),
                ("Que sigue: 1, 1, 2, 3, 5, ...?", "8", new[] { "6", "7", "10" }),
                ("Completa: A, C, E, G, ...?", "I", new[] { "H", "F", "J" }),
                ("Que sigue: 3, 6, 9, 12, ...?", "15", new[] { "14", "16", "18" }),
                ("Que sigue: 100, 90, 80, 70, ...?", "60", new[] { "65", "50", "75" }),
                ("Que sigue: Z, Y, X, ...?", "W", new[] { "V", "U", "A" }),
                ("Que sigue: 5, 10, 15, 20, ...?", "25", new[] { "30", "24", "26" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarTeoriaColor(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Cuales son los colores primarios?", "Rojo, Azul, Amarillo", new[] { "Verde, Naranja, Morado", "Blanco, Negro, Gris", "Rosa, Celeste, Marron" }),
                ("Que color sale de mezclar azul y amarillo?", "Verde", new[] { "Morado", "Naranja", "Marron" }),
                ("Que color sale de mezclar rojo y azul?", "Morado", new[] { "Verde", "Naranja", "Rosa" }),
                ("Que son colores calidos?", "Rojo, Naranja, Amarillo", new[] { "Azul, Verde, Morado", "Negro, Blanco, Gris", "Rosa, Celeste, Lila" }),
                ("Que color complementario tiene el rojo?", "Verde", new[] { "Azul", "Amarillo", "Naranja" }),
                ("Cuales son los colores secundarios?", "Verde, Naranja, Morado", new[] { "Rojo, Azul, Amarillo", "Blanco, Negro, Gris", "Rosa, Celeste, Marron" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarResolucionConflictos(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Si dos amigos quieren el mismo juguete, que hacer?", "Turnarse para jugar", new[] { "Pelear", "Quitarlo", "Llorar" }),
                ("Si alguien te molesta en clase, que debes hacer?", "Decirle al profesor", new[] { "Golpearlo", "Ignorar siempre", "Gritar" }),
                ("Como resolver un desacuerdo?", "Hablar y escuchar", new[] { "Gritar mas fuerte", "No hablarle", "Hacer trampa" }),
                ("Si te equivocas y lastimas a alguien?", "Pedir perdon sincero", new[] { "Esconderte", "Culpar a otro", "Reirte" }),
                ("Que hacer si ves a alguien solo en el recreo?", "Invitarlo a jugar", new[] { "Ignorarlo", "Reirte", "Señalarlo" }),
                ("Si rompes algo sin querer, que haces?", "Admitirlo", new[] { "Esconderlo", "Culpar a otro", "Llorar" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        private PreguntaGenerada GenerarEmpatiaAvanzada(Random rnd)
        {
            var pregs = new List<(string q, string a, string[] w)>
            {
                ("Si tu amigo esta nervioso por un examen, que haces?", "Lo animas y apoyas", new[] { "Te burlas", "Lo ignoras", "Le dices que reprobara" }),
                ("Como te sentirias si te excluyen de un juego?", "Triste y solo", new[] { "Feliz", "No me importa", "Enojado y vengativo" }),
                ("Que es la empatia?", "Entender como se siente otro", new[] { "Ser el mejor", "Ganar siempre", "Tener razon" }),
                ("Si alguien llora, que debes hacer primero?", "Preguntar que le pasa", new[] { "Reirte", "Irte rapido", "Decirle que no llore" }),
                ("Como demuestras que te importa alguien?", "Escuchandolo con atencion", new[] { "Dandole ordenes", "Ignorandolo", "Hablandole de ti" }),
                ("Como te sientes si te felicitan?", "Feliz y orgulloso", new[] { "Enojado", "Triste", "Aburrido" })
            };
            var p = pregs.OrderBy(_ => rnd.Next()).First();
            var opts = new List<string> { p.a }; opts.AddRange(p.w);
            return new PreguntaGenerada { Texto = p.q, Opciones = opts.OrderBy(_ => rnd.Next()).ToList(), RespuestaCorrecta = p.a };
        }

        // ============================================================
        //   CARD "¿SABÍAS QUE...?" — frase aleatoria con animación
        // ------------------------------------------------------------
        //   Antes era un MessageBox con texto fijo. Ahora elegimos una
        //   frase de un pool variado y la mostramos en un overlay con
        //   leve fade-in + scale. Auto-cierra en 5s o por click.
        // ============================================================

        private static readonly (string emoji, string texto)[] _frasesSabias = new[]
        {
            ("🧠", "Tu cerebro se vuelve más fuerte cada vez que aprendes algo nuevo."),
            ("⚡", "Equivocarse también es aprender: cada error entrena tu mente."),
            ("🌱", "Aprender es como regar una planta. Hazlo todos los días, aunque sea un poquito."),
            ("👀", "Leer despacio te ayuda a entender mejor que leer rápido."),
            ("🎯", "Si te concentras 10 minutos sin distracciones, aprendes más que en 1 hora dispersa."),
            ("💭", "Pensar antes de responder es de personas valientes y sabias."),
            ("🌟", "Cada actividad terminada deja una huella nueva en tu memoria."),
            ("🦋", "El cerebro de los niños crece muy rápido: lo que practicas hoy te durará años."),
            ("🧩", "Los problemas difíciles son los que te hacen crecer más por dentro."),
            ("🔬", "Los científicos también se equivocan. Lo que hacen es seguir intentando."),
            ("💪", "La concentración es un músculo: cuanto más la usas, más fuerte se pone."),
            ("📚", "Leer es como viajar sin moverte del lugar."),
            ("✨", "No existen personas tontas, solo personas que aún no han practicado lo suficiente."),
            ("🎨", "La creatividad nace cuando mezclas cosas que ya sabes de formas nuevas."),
            ("🌈", "Aprender en distintos ratos del día queda mejor grabado que aprender todo de golpe."),
            ("🦉", "Dormir bien hace que tu cerebro organice lo que aprendiste durante el día."),
            ("🚀", "Tu cerebro forma conexiones nuevas mientras lees esto. ¡En serio!"),
            ("🍎", "Comer fruta y tomar agua ayuda a que tu cerebro funcione mejor."),
            ("🎵", "La música tranquila puede ayudarte a concentrarte mejor cuando estudias."),
            ("👣", "Pequeños pasos cada día llegan más lejos que un solo gran esfuerzo."),
        };



        private void MostrarSabiasCard()
        {
            try
            {
                var (emoji, texto) = _frasesSabias[new Random().Next(_frasesSabias.Length)];
                TxtSabiasEmoji.Text = emoji;
                TxtSabiasContenido.Text = texto;
                OverlaySabias.Visibility = Visibility.Visible;
                OverlaySabias.Opacity = 0;

                // Fade + scale-in suave
                var fade = new System.Windows.Media.Animation.DoubleAnimation(0, 1,
                    new Duration(TimeSpan.FromMilliseconds(220)))
                { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut } };
                OverlaySabias.BeginAnimation(UIElement.OpacityProperty, fade);

                if (CardSabias.RenderTransform is System.Windows.Media.ScaleTransform st)
                {
                    var sx = new System.Windows.Media.Animation.DoubleAnimation(0.85, 1.0,
                        new Duration(TimeSpan.FromMilliseconds(280)))
                    { EasingFunction = new System.Windows.Media.Animation.BackEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut, Amplitude = 0.4 } };
                    st.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty, sx);
                    st.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty, sx);
                }

                // No auto-close timer - the card remains open until manual tap/dismissal
            }
            catch { OverlaySabias.Visibility = Visibility.Collapsed; }
        }

        private void OcultarSabiasCard()
        {
            var fade = new System.Windows.Media.Animation.DoubleAnimation(1, 0,
                new Duration(TimeSpan.FromMilliseconds(180)));
            fade.Completed += (_, __) => OverlaySabias.Visibility = Visibility.Collapsed;
            OverlaySabias.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        private void OverlaySabias_Click(object sender, MouseButtonEventArgs e)
        {
            OcultarSabiasCard();
        }

        private void BtnTTS_Click(object sender, RoutedEventArgs e)
        {
            if (_tts == null) return;
            string texto = TxtPregunta.Text;
            if (string.IsNullOrEmpty(texto)) return;
            _tts.SpeakAsyncCancelAll();
            _tts.SpeakAsync(texto);
        }

        protected override void OnClosed(EventArgs e)
        {
            _tts?.SpeakAsyncCancelAll();
            _tts?.Dispose();
            _tts = null;
            base.OnClosed(e);
        }

        private class PreguntaGenerada
        {
            public int IdPregunta { get; set; } = 0;
            public string Texto { get; set; } = "";
            public List<string> Opciones { get; set; } = new();
            public string RespuestaCorrecta { get; set; } = "";
            public string Explicacion { get; set; } = "";
            public string Concepto { get; set; } = "";
            public int Nivel { get; set; } = 1;
        }
    }
}