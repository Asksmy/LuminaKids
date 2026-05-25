using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using LuminaKids.Controls;
using LuminaKids.Data;
using LuminaKids.Helpers;
using LuminaKids.Models;
using LuminaKids.Themes;
using Microsoft.VisualBasic;

namespace LuminaKids;

public partial class MainAdminWindow : Window
{
	private readonly Usuario? _admin;

	// Guarda anti-recursión: cuando estamos aplicando un tema desde código,
	// evitamos que el SelectionChanged del ComboBox se procese y dispare otro
	// ciclo (SelectionChanged → SetCurrent → ThemeChanged → ApplyAdminTheme).
	private bool _applyingTheme;

	// Handler guardado para poder desuscribirnos al cerrar la ventana.
	private EventHandler? _themeChangedHandler;

	public MainAdminWindow(Usuario admin)
	{
		try
		{
			InitializeComponent();
			_admin = admin;
			
			if (TxtAdminNombre != null)
				TxtAdminNombre.Text = _admin.NombreCompleto;

			if (CboAdminTheme != null)
			{
				_applyingTheme = true;
				try
				{
					CboAdminTheme.ItemsSource = ThemeManager.Themes.Values;
					CboAdminTheme.DisplayMemberPath = "DisplayName";
					CboAdminTheme.SelectedItem = ThemeManager.Current;
				}
				finally { _applyingTheme = false; }
			}

			ApplyAdminTheme();

			// Suscripción a cambios globales de tema, con desuscripción al cerrar
			// para evitar fugas de memoria si la ventana se reabre varias veces.
			_themeChangedHandler = (s, e) => Dispatcher.Invoke(ApplyAdminTheme);
			ThemeManager.ThemeChanged += _themeChangedHandler;
			Closed += (s, e) =>
			{
				if (_themeChangedHandler != null)
					ThemeManager.ThemeChanged -= _themeChangedHandler;
			};

			CargarDashboardAsync();

			// Cargar notificaciones inicial — fire-and-forget, no bloquea el constructor.
			// Las excepciones quedan atrapadas dentro del propio método.
			_ = RefrescarNotificacionesAsync();
		}
		catch (Exception ex)
		{
			File.WriteAllText("admin_crash.log", $"[{DateTime.Now}] CRASH IN CONSTRUCTOR: {ex.Message}\n{ex.StackTrace}\nInner: {ex.InnerException?.Message}");
			LuminaDialog.Error("Error crítico al iniciar el panel de administración. Se ha generado 'admin_crash.log'.", "Error Fatal");
			this.Close();
		}
	}

	// ===== EVENTOS DEL TITLE BAR PERSONALIZADO =====
	private void TitleBar_MouseDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
	{
		if (e.ChangedButton == System.Windows.Input.MouseButton.Left)
			this.DragMove();
	}

	private void BtnMinimize_Click(object sender, RoutedEventArgs e)
	{
		this.WindowState = WindowState.Minimized;
	}

	private void BtnMaximize_Click(object sender, RoutedEventArgs e)
	{
		if (this.WindowState == WindowState.Maximized)
		{
			this.WindowState = WindowState.Normal;
		}
		else
		{
			this.WindowState = WindowState.Maximized;
		}
	}

	private void BtnCloseWindow_Click(object sender, RoutedEventArgs e)
	{
		this.Close();
	}

	private async void CargarDashboardAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Visión General";
			(int total, int activos, int totalPuntos) stats = await DatabaseHelper.GetEstadisticasGeneralesAsync();
			Dictionary<string, int> statsActividades = await DatabaseHelper.GetEstadisticasActividadesAsync();
			TxtStatTotal.Text = stats.total.ToString();
			TxtStatActivos.Text = stats.activos.ToString();
			TxtStatActividades.Text = statsActividades.Values.Sum().ToString();
			TxtStatPuntos.Text = stats.totalPuntos.ToString();
			List<AreaStatViewModel> listStats = new List<AreaStatViewModel>();
			int maxActs = ((statsActividades.Values.Count <= 0) ? 1 : statsActividades.Values.Max());
			if (maxActs == 0)
			{
				maxActs = 1;
			}
			string[] areasDef = new string[6] { "Matemáticas", "Lectura", "Ciencias", "Creatividad", "Socio-Emocional", "Motricidad" };
			string[] array = areasDef;
			foreach (string area in array)
			{
			int val = 0;
				var compareInfo = System.Globalization.CultureInfo.InvariantCulture.CompareInfo;
				foreach (var kv in statsActividades)
				{
					if (compareInfo.Compare(kv.Key, area, System.Globalization.CompareOptions.IgnoreNonSpace | System.Globalization.CompareOptions.IgnoreCase) == 0)
					{ val = kv.Value; break; }
				}
				double width = (double)val / (double)maxActs * 100.0;
				if (width == 0.0)
				{
					width = 5.0;
				}
				listStats.Add(new AreaStatViewModel
				{
					Nombre = area,
					Icono = IconHelper.GetAreaIcon(area),
					Valor = val,
					ColorBarra = IconHelper.GetAreaColor(area),
					BarWidth = width
				});
			}
			ListaEstadisticas.ItemsSource = listStats.OrderByDescending((AreaStatViewModel x) => x.Valor);
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error al cargar Dashboard: " + ex2.Message);
		}
	}

	private async void CargarEstudiantesAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Directorio de Alumnos";
			List<Usuario> estudiantes = await DatabaseHelper.GetEstudiantesAsync();
			ListaEstudiantes.ItemsSource = estudiantes.Select((Usuario e) => new UsuarioViewModel(e)).ToList();
			TxtContEstudiantes.Text = $"{estudiantes.Count} alumnos registrados";
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void CargarLogrosAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Catálogo de Logros";
			List<Logro> logros = await DatabaseHelper.GetTodosLogrosAsync();
			foreach (Logro l in logros)
			{
				l.Icono = IconHelper.GetLogroIcon(l.Nombre);
				if (l.Descripcion != null)
				{
					l.Descripcion = l.Descripcion.Replace("MantÃ©n", "Mantén").Replace("acciÃ³n", "acción").Replace("dÃ\u00adas", "días");
				}
			}
			ListaLogros.ItemsSource = logros;
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void CargarObservacionesAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Registro de Observaciones";
			List<Observacion> obs = await DatabaseHelper.GetTodasObservacionesAsync();
			ListaObservaciones.ItemsSource = obs.Select((Observacion o) => new ObservacionViewModel(o)).ToList();
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void CargarPagosAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Gestión de Pagos";
			(int totalRecaudado, int pendientes, int becados) resumen = await DatabaseHelper.GetResumenPagosAsync();
			TxtPagoRecaudado.Text = $"RD${resumen.totalRecaudado:N0}";
			TxtPagoPendientes.Text = resumen.pendientes.ToString();
			TxtPagoBecados.Text = resumen.becados.ToString();
			List<Usuario> estudiantes = await DatabaseHelper.GetEstudiantesAsync();
			ListaPagos.ItemsSource = estudiantes.Select((Usuario e) => new UsuarioViewModel(e)).ToList();
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void CargarHistorialAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Historial Global";
			List<HistorialActividad> historial = await DatabaseHelper.GetHistorialGlobalAsync();
			ListaHistorialGlobal.ItemsSource = historial.Select((HistorialActividad h) => new HistorialGlobalViewModel(h)).ToList();
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void CargarReportesAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Reportes y Análisis";
			string[] medallas = new string[5] { "\ud83e\udd47", "\ud83e\udd48", "\ud83e\udd49", "4\ufe0f\u20e3", "5\ufe0f\u20e3" };
			List<(string nombre, int puntos, string avatar)> topEst = await DatabaseHelper.GetTopEstudiantesAsync();
			ListaTopEstudiantes.ItemsSource = topEst.Select<(string, int, string), TopItemViewModel>(((string nombre, int puntos, string avatar) t, int i) => new TopItemViewModel
			{
				Medalla = ((i < medallas.Length) ? medallas[i] : $"{i + 1}"),
				Nombre = t.nombre,
				Valor = t.puntos,
				EsPuntos = true
			}).ToList();
			List<(string nombre, int veces)> topAct = await DatabaseHelper.GetTopActividadesAsync();
			ListaTopActividades.ItemsSource = topAct.Select<(string, int), TopItemViewModel>(((string nombre, int veces) t, int i) => new TopItemViewModel
			{
				Medalla = ((i < medallas.Length) ? medallas[i] : $"{i + 1}"),
				Nombre = t.nombre,
				Valor = t.veces,
				EsPuntos = false
			}).ToList();
			int inactivos = await DatabaseHelper.GetEstudiantesInactivosCountAsync();
			TxtInactivos.Text = $"{inactivos} estudiantes sin actividad en los últimos 7 días";

			// ===== NUEVOS REPORTES VISUALES =====
			await CargarCurvaActividad30diasAsync();
			await CargarDistribucionPlanesAsync();
			await CargarEstudiantesRiesgoAsync();
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	/// <summary>
	/// Genera la curva de actividad de los últimos 30 días como barras WPF.
	/// Cada barra es un Rectangle dimensionado según el valor del día.
	/// </summary>
	private async System.Threading.Tasks.Task CargarCurvaActividad30diasAsync()
	{
		var datos = await DatabaseHelper.GetCurvaActividad30DiasAsync();
		StackBarras.Children.Clear();

		int max = datos.Count > 0 ? datos.Max(d => d.conteo) : 0;
		if (max == 0) max = 1; // evitar división por cero

		int total = datos.Sum(d => d.conteo);
		TxtTotalActividades30d.Text = $"Total: {total} actividades completadas en el periodo";

		double anchoBarra = 16;
		double margen = 2;

		foreach (var (fecha, count) in datos)
		{
			double altura = count == 0 ? 2 : (count * 1.0 / max) * 130;

			var barra = new System.Windows.Controls.Border
			{
				Width = anchoBarra,
				Height = altura,
				Margin = new System.Windows.Thickness(margen, 0, margen, 0),
				CornerRadius = new System.Windows.CornerRadius(3, 3, 0, 0),
				Background = count == 0
					? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xE5, 0xE5, 0xE5))
					: new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x5D, 0xAD, 0xE2)),
				ToolTip = $"{fecha:dd MMM}: {count} actividades",
				VerticalAlignment = System.Windows.VerticalAlignment.Bottom
			};
			StackBarras.Children.Add(barra);
		}

		if (datos.Count > 0)
		{
			TxtFechaInicio.Text = datos[0].fecha.ToString("dd MMM");
			TxtFechaFin.Text = datos[datos.Count - 1].fecha.ToString("dd MMM");
		}
	}

	private async System.Threading.Tasks.Task CargarDistribucionPlanesAsync()
	{
		var datos = await DatabaseHelper.GetDistribucionPlanesAsync();
		int totalSum = datos.Sum(d => d.conteo);
		int tempTotalSum = totalSum == 0 ? 1 : totalSum;

		// Colores asignados ciclando por plan
		var colores = new[] { "#3E77C0", "#F8B739", "#27AE60", "#A569BD", "#FF6B6B" };

		var lista = datos.Select((d, i) =>
		{
			double pct = (d.conteo * 100.0) / tempTotalSum;
			return new DistribucionPlanVM
			{
				NombrePlan = d.plan,
				BarWidth = pct * 1.8, // 100% → 180px
				CountStr = $"{d.conteo} ({pct:F0}%)",
				ColorBarra = (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom(colores[i % colores.Length])!
			};
		}).ToList();
		ListaDistribucionPlanes.ItemsSource = lista;

		// Calcular resumen de métricas dinámicas
		int totalAlumnos = totalSum;
		int pagoAlumnos = 0;
		int gratisAlumnos = 0;
		decimal ingresosEstimados = 0;

		foreach (var d in datos)
		{
			string planName = d.plan ?? "";
			if (planName.Contains("Premium", System.StringComparison.OrdinalIgnoreCase))
			{
				pagoAlumnos += d.conteo;
				ingresosEstimados += d.conteo * 1200;
			}
			else if (planName.Contains("Estandar", System.StringComparison.OrdinalIgnoreCase) || 
			         planName.Contains("Estándar", System.StringComparison.OrdinalIgnoreCase))
			{
				pagoAlumnos += d.conteo;
				ingresosEstimados += d.conteo * 500;
			}
			else
			{
				gratisAlumnos += d.conteo;
			}
		}

		TxtResumenTotalAlumnos.Text = totalAlumnos.ToString();
		TxtResumenIngresos.Text = $"RD$ {ingresosEstimados:N0}";
		
		double pctPago = totalAlumnos == 0 ? 0 : (pagoAlumnos * 100.0) / totalAlumnos;
		ProgressSuscripcionesPago.Value = pctPago;
		TxtSuscripcionesRatio.Text = $"{pagoAlumnos} Pago / {gratisAlumnos} Gratis";
	}

	private async System.Threading.Tasks.Task CargarEstudiantesRiesgoAsync()
	{
		var datos = await DatabaseHelper.GetEstudiantesEnRiesgoAsync(10);
		var lista = datos.Select(d => new RiesgoVM
		{
			Nombre = d.nombre,
			Motivo = d.motivo,
			DiasInactivo = d.diasInactivo >= 999 ? "—" : $"{d.diasInactivo}d"
		}).ToList();
		ListaRiesgo.ItemsSource = lista;
		TxtSinRiesgo.Visibility = lista.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	private void CargarConfigAsync()
	{
		TxtHeaderTitulo.Text = "Configuración";
	}

	private void OcultarPaneles()
	{
		if (PanelDashboard != null)
		{
			PanelDashboard.Visibility = Visibility.Collapsed;
			PanelEstudiantes.Visibility = Visibility.Collapsed;
			PanelLogros.Visibility = Visibility.Collapsed;
			PanelObservaciones.Visibility = Visibility.Collapsed;
			PanelPagos.Visibility = Visibility.Collapsed;
			PanelHistorial.Visibility = Visibility.Collapsed;
			PanelReportes.Visibility = Visibility.Collapsed;
			PanelTienda.Visibility = Visibility.Collapsed;
			PanelCatalogo.Visibility = Visibility.Collapsed;
			PanelConfig.Visibility = Visibility.Collapsed;
		}
	}

	private void BtnMenu_Checked(object sender, RoutedEventArgs e)
	{
		if (PanelDashboard != null)
		{
			OcultarPaneles();
			if (sender == BtnMenuDash)
			{
				PanelDashboard.Visibility = Visibility.Visible;
				CargarDashboardAsync();
			}
			else if (sender == BtnMenuEstudiantes)
			{
				PanelEstudiantes.Visibility = Visibility.Visible;
				CargarEstudiantesAsync();
			}
			else if (sender == BtnMenuLogros)
			{
				PanelLogros.Visibility = Visibility.Visible;
				CargarLogrosAsync();
			}
			else if (sender == BtnMenuObs)
			{
				PanelObservaciones.Visibility = Visibility.Visible;
				CargarObservacionesAsync();
			}
			else if (sender == BtnMenuPagos)
			{
				PanelPagos.Visibility = Visibility.Visible;
				CargarPagosAsync();
			}
			else if (sender == BtnMenuHistorial)
			{
				PanelHistorial.Visibility = Visibility.Visible;
				CargarHistorialAsync();
			}
			else if (sender == BtnMenuReportes)
			{
				PanelReportes.Visibility = Visibility.Visible;
				CargarReportesAsync();
			}
			else if (sender == BtnMenuTienda)
			{
				PanelTienda.Visibility = Visibility.Visible;
				CargarTiendaAsync();
			}
			else if (sender == BtnMenuCatalogo)
			{
				PanelCatalogo.Visibility = Visibility.Visible;
				CargarCatalogoAsync();
			}
			else if (sender == BtnMenuConfig)
			{
				PanelConfig.Visibility = Visibility.Visible;
				CargarConfigAsync();
			}
		}
	}

	private const string PlaceholderBuscar = "\ud83d\udd0d Buscar alumno...";

	private void TxtBuscar_GotFocus(object sender, RoutedEventArgs e)
	{
		if (TxtBuscarAlumno.Text == PlaceholderBuscar)
		{
			TxtBuscarAlumno.Text = "";
			TxtBuscarAlumno.Foreground = (System.Windows.Media.Brush)FindResource("AdminMainTextBrush");
		}
	}

	private void TxtBuscar_LostFocus(object sender, RoutedEventArgs e)
	{
		if (string.IsNullOrWhiteSpace(TxtBuscarAlumno.Text))
		{
			TxtBuscarAlumno.Text = PlaceholderBuscar;
			TxtBuscarAlumno.Foreground = (System.Windows.Media.Brush)FindResource("AdminSecondaryTextBrush");
		}
	}

	private async void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e)
	{
		// El evento TextChanged se dispara durante InitializeComponent cuando WPF
		// asigna el Text inicial del XAML — en ese momento controles como
		// PanelEstudiantes / ListaEstudiantes todavía son null. Ignoramos
		// cualquier disparo previo a IsLoaded.
		if (!IsLoaded) return;

		string query = TxtBuscarAlumno.Text.Trim();
		if (query == PlaceholderBuscar || query == PlaceholderBuscar.Trim() || string.IsNullOrWhiteSpace(query))
		{
			return;
		}
		if (PanelEstudiantes.Visibility != Visibility.Visible)
		{
			OcultarPaneles();
			PanelEstudiantes.Visibility = Visibility.Visible;
			BtnMenuEstudiantes.IsChecked = true;
			TxtHeaderTitulo.Text = "Directorio de Alumnos";
		}
		try
		{
			List<Usuario> estudiantes = await DatabaseHelper.GetEstudiantesAsync();
			List<Usuario> filtrados = estudiantes.Where((Usuario est) => est.NombreCompleto.Contains(query, StringComparison.OrdinalIgnoreCase) || est.NombreUsuario.Contains(query, StringComparison.OrdinalIgnoreCase) || (est.Condicion ?? "").Contains(query, StringComparison.OrdinalIgnoreCase) || (est.Plan ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
			ListaEstudiantes.ItemsSource = filtrados.Select((Usuario u) => new UsuarioViewModel(u)).ToList();
			TxtContEstudiantes.Text = $"{filtrados.Count} de {estudiantes.Count} alumnos";
		}
		catch
		{
		}
	}

	private void BtnVerPerfil_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel dataContext })
		{
			PerfilEstudianteWindow perfilEstudianteWindow = new PerfilEstudianteWindow(dataContext.Usuario, _admin!);
			perfilEstudianteWindow.Owner = this;
			perfilEstudianteWindow.ShowDialog();
		}
	}

	private void BtnObservar_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel dataContext })
		{
			ObservacionDialog observacionDialog = new ObservacionDialog(dataContext.Usuario, _admin!);
			observacionDialog.Owner = this;
			observacionDialog.ShowDialog();
			if (PanelObservaciones.Visibility == Visibility.Visible)
			{
				CargarObservacionesAsync();
			}
		}
	}

	private void BtnRegalo_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel dataContext })
		{
			EnviarRegaloDialog enviarRegaloDialog = new EnviarRegaloDialog(dataContext.Usuario);
			enviarRegaloDialog.Owner = this;
			enviarRegaloDialog.ShowDialog();
		}
	}

	private void BtnEditar_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel dataContext })
		{
			EditarEstudianteDialog editarEstudianteDialog = new EditarEstudianteDialog(dataContext.Usuario);
			editarEstudianteDialog.Owner = this;
			if (editarEstudianteDialog.ShowDialog() == true)
			{
				CargarEstudiantesAsync();
			}
		}
	}

	private async void BtnDesactivar_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel est } &&
            LuminaDialog.Confirm($"¿Desactivar al estudiante {est.NombreCompleto}?\nEsto impedirá que pueda iniciar sesión.", "Confirmar"))
		{
			try
			{
				await DatabaseHelper.DesactivarEstudianteAsync(est.Usuario.Id);
				LuminaDialog.Success("✅ Estudiante desactivado.", "Éxito");
				CargarEstudiantesAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error: " + ex.Message);
			}
		}
	}

	private async void BtnExportarCSV_Click(object sender, RoutedEventArgs e)
	{
		try
		{
			List<Usuario> estudiantes = await DatabaseHelper.GetEstudiantesAsync();
			if (estudiantes == null || estudiantes.Count == 0)
			{
				LuminaDialog.Warning("No hay estudiantes para exportar.", "Aviso");
				return;
			}
			string filePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Personal), "Directorio_Lumina_Kids.csv");
			StringBuilder sb = new StringBuilder();
			sb.AppendLine("Nombre,Usuario,Correo,Condición,Plan,Pagado,Precio Plan");
			foreach (Usuario est in estudiantes)
			{
				string condicion = (est.Condicion ?? "").Replace(",", " ");
				string plan = (est.Plan ?? "").Replace(",", " ");
				StringBuilder stringBuilder = sb;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(7, 8, stringBuilder);
				handler.AppendFormatted(est.Nombre);
				handler.AppendLiteral(" ");
				handler.AppendFormatted(est.Apellido);
				handler.AppendLiteral(",");
				handler.AppendFormatted(est.NombreUsuario);
				handler.AppendLiteral(",");
				handler.AppendFormatted(est.Correo);
				handler.AppendLiteral(",");
				handler.AppendFormatted(condicion);
				handler.AppendLiteral(",");
				handler.AppendFormatted(plan);
				handler.AppendLiteral(",");
				handler.AppendFormatted(est.Pagado ? "Sí" : "No");
				handler.AppendLiteral(",");
				handler.AppendFormatted(est.PrecioPlan);
				stringBuilder.AppendLine(ref handler);
			}
			File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
			LuminaDialog.Success("✅ Exportación exitosa.\nArchivo guardado en:\n" + filePath, "Exportar a CSV");
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error al exportar: " + ex2.Message);
		}
	}

	private void BtnGenerarFactura_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel dataContext })
		{
			try
			{
				Usuario usuario = dataContext.Usuario;
				string pdfPath = InvoiceGenerator.GenerateInvoice(usuario);
				LuminaDialog.Success("🧾 Factura generada en PDF exitosamente.\n\nGuardada en:\n" + pdfPath, "Factura Generada");
				Process.Start(new ProcessStartInfo(pdfPath)
				{
					UseShellExecute = true
				});
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al generar factura en PDF: " + ex.Message);
			}
		}
	}

	private void BtnRegaloGlobal_Click(object sender, RoutedEventArgs e)
	{
		EnviarRegaloDialog enviarRegaloDialog = new EnviarRegaloDialog(new Usuario
		{
			Nombre = "TODOS",
			Apellido = "LOS ESTUDIANTES"
		});
		enviarRegaloDialog.Title = "\ud83d\udce3 Anuncio / Regalo Global";
		// Nota: poner 0 puntos para enviar solo el mensaje sin regalo
		enviarRegaloDialog.Owner = this;
		if (enviarRegaloDialog.ShowDialog() != true)
		{
		}
	}

	private async void BtnTogglePago_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: UsuarioViewModel est })
		{
			try
			{
				await DatabaseHelper.MarcarPagadoAsync(pagado: !est.Usuario.Pagado, idUsuario: est.Usuario.Id);
				CargarPagosAsync();
				// La barra superior puede tener stats agregadas obsoletas tras cobrar.
				_ = RefrescarNotificacionesAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error: " + ex.Message);
			}
		}
	}

	private async void BtnCambiarPassAdmin_Click(object sender, RoutedEventArgs e)
	{
		string actual = TxtPassActual.Password;
		string nueva = TxtPassNueva.Password;
		if (string.IsNullOrEmpty(actual) || string.IsNullOrEmpty(nueva))
		{
			LuminaDialog.Warning("Completa ambos campos.", "Error");
			return;
		}
		if (nueva.Length < 4)
		{
			LuminaDialog.Warning("La nueva contraseña debe tener al menos 4 caracteres.", "Error");
			return;
		}
		try
		{
			if (!(_admin != null && await DatabaseHelper.VerificarContrasenaAsync(_admin.Id, actual)))
			{
				LuminaDialog.Warning("Contraseña actual incorrecta.", "Error");
				return;
			}
			if (_admin != null) await DatabaseHelper.CambiarContrasenaAsync(_admin.Id, nueva);
			LuminaDialog.Success("✅ Contraseña actualizada correctamente.", "Éxito");
			TxtPassActual.Clear();
			TxtPassNueva.Clear();
		}
		catch (Exception ex)
		{
			LuminaDialog.Error("Error: " + ex.Message);
		}
	}

	private void BtnCerrar_Click(object sender, RoutedEventArgs e)
	{
		if (LuminaDialog.Confirm("¿Estás seguro que quieres cerrar sesión?", "Cerrar Sesión"))
		{
			new LoginWindow().Show();
			Close();
		}
	}

	private async void CargarTiendaAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Tienda de Recompensas";
			List<Recompensa> items = await DatabaseHelper.GetTodasRecompensasAdminAsync();
			ListaTiendaAdmin.ItemsSource = items.Select((Recompensa r) => new RecompensaAdminViewModel(r)).ToList();
		}
		catch (Exception ex)
		{
			Exception ex2 = ex;
			LuminaDialog.Error("Error: " + ex2.Message);
		}
	}

	private async void BtnAgregarRecompensa_Click(object sender, RoutedEventArgs e)
	{
		var dlg = new RecompensaDialog();
		dlg.Owner = this;
		if (dlg.ShowDialog() == true)
		{
			try
			{
				await DatabaseHelper.AgregarRecompensaAsync(
					dlg.NombreResult, 
					dlg.DescripcionResult, 
					dlg.IconoResult, 
					dlg.CategoriaResult, 
					dlg.CostoResult, 
					dlg.ValorResult
				);
				LuminaDialog.Success("✅ Recompensa agregada con éxito.", "Éxito", this);
				CargarTiendaAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al agregar recompensa: " + ex.Message, "Error", this);
			}
		}
	}

	private async void BtnEditarRecompensa_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: RecompensaAdminViewModel vm })
		{
			var dlg = new RecompensaDialog(vm.Recompensa);
			dlg.Owner = this;
			if (dlg.ShowDialog() == true)
			{
				try
				{
					await DatabaseHelper.EditarRecompensaAsync(
						vm.Id, 
						dlg.NombreResult, 
						dlg.DescripcionResult, 
						dlg.IconoResult, 
						dlg.CostoResult, 
						dlg.ValorResult, 
						vm.Activo
					);
					LuminaDialog.Success("✅ Recompensa actualizada con éxito.", "Éxito", this);
					CargarTiendaAsync();
				}
				catch (Exception ex)
				{
					LuminaDialog.Error("Error al editar recompensa: " + ex.Message, "Error", this);
				}
			}
		}
	}

	private async void BtnDesactivarRecompensa_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: RecompensaAdminViewModel vm } &&
            LuminaDialog.Confirm($"¿Desactivar la recompensa \"{vm.Nombre}\"?\nYa no aparecerá en la tienda de los alumnos.", "Desactivar Recompensa", this))
		{
			try
			{
				await DatabaseHelper.EliminarRecompensaAsync(vm.Id);
				LuminaDialog.Success("✅ Recompensa desactivada.", "Éxito", this);
				CargarTiendaAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al desactivar: " + ex.Message, "Error", this);
			}
		}
	}

	private async void BtnActivarRecompensa_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: RecompensaAdminViewModel vm })
		{
			try
			{
				await DatabaseHelper.EditarRecompensaAsync(
					vm.Id,
					vm.Nombre,
					vm.Descripcion ?? "",
					vm.Icono,
					vm.CostoSp,
					vm.Valor,
					activo: true
				);
				LuminaDialog.Success("✅ Recompensa activada. Volverá a aparecer en la tienda.", "Éxito", this);
				CargarTiendaAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al activar recompensa: " + ex.Message, "Error", this);
			}
		}
	}

	private async void BtnEliminarRecompensaDefinitivamente_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button { DataContext: RecompensaAdminViewModel vm } &&
            LuminaDialog.Confirm($"¿Eliminar definitivamente la recompensa \"{vm.Nombre}\"?\nEsta acción no se puede deshacer y limpiará todo su historial de canje.", "Eliminar Permanentemente", this))
		{
			try
			{
				await DatabaseHelper.EliminarRecompensaDefinitivamenteAsync(vm.Id);
				LuminaDialog.Success("✅ Recompensa eliminada definitivamente de la base de datos.", "Éxito", this);
				CargarTiendaAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al eliminar definitivamente: " + ex.Message, "Error", this);
			}
		}
	}

	private async void BtnLluviaEstrellas_Click(object sender, RoutedEventArgs e)
	{
		if (LuminaDialog.Confirm("¿Activar Lluvia de Estrellas (Doble XP y Puntos) por 1 hora?", "Modo Jefe"))
		{
			try
			{
				await DatabaseHelper.CrearEventoGlobalAsync("Lluvia de Estrellas", "DobleXP", DateTime.Now, DateTime.Now.AddHours(1.0), 2.0);
				LuminaDialog.Success("¡Evento activado con éxito! Todos los estudiantes recibirán el doble de puntos durante la próxima hora.", "Evento Activo");
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error al activar el evento: " + ex.Message);
			}
		}
	}

	private void ApplyAdminTheme()
	{
		try
		{
			LuminaTheme current = ThemeManager.Current;
			if (FindName("FondoAnimado") is StarFieldCanvas starFieldCanvas)
			{
				starFieldCanvas.BackgroundBrush = current.BackgroundBrush;
				starFieldCanvas.StarColor = current.StarColor;
			}
			if (FindName("SidebarBorder") is Border border)
			{
				if (current.Id == "Base")
				{
					border.Background = (Brush)FindResource("GradSidebar");
				}
				else
				{
					border.Background = current.SidebarBrush;
				}
			}
			// Etiquetas de sección del sidebar (MENÚ PRINCIPAL, GESTIÓN, SISTEMA)
			base.Resources["AdminSidebarLabelBrush"] = current.SidebarIsLight
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555577"))
				: new SolidColorBrush((Color)ColorConverter.ConvertFromString("#8B91C8"));

			// AdminMainTextBrush usa ContentIsLight (fondo del área principal), no SidebarIsLight
			bool cl = current.ContentIsLight;
			base.Resources["AdminMainTextBrush"]  = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#2C3E50"))
				: new SolidColorBrush(Colors.White);
			base.Resources["AdminSecondaryTextBrush"] = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#555566"))
				: new SolidColorBrush((Color)ColorConverter.ConvertFromString("#A0A6DA"));
			base.Resources["AdminCardBgBrush"]    = cl
				? new SolidColorBrush(Colors.White)
				: new SolidColorBrush(Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF)); // Translucent glass in dark mode
			base.Resources["AdminHeaderBgBrush"]  = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#0A000000")) // Subtle dark transparency in light mode
				: new SolidColorBrush(Color.FromArgb(0x0C, 0xFF, 0xFF, 0xFF)); // Highly transparent "liquid glass" header in dark mode
			base.Resources["AdminBorderBrush"] = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2E8F0"))
				: new SolidColorBrush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF)); // Subtle white glass glow border
			base.Resources["AdminItemBgBrush"] = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8FAFC"))
				: new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
			base.Resources["NotifItemBgBrush"] = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F7F7FB"))
				: new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1D1C3B"));
			base.Resources["NotifItemHoverBgBrush"] = cl
				? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#EEF0FA"))
				: new SolidColorBrush((Color)ColorConverter.ConvertFromString("#343557"));

			if (FindName("BtnLogout") is Button btnLogout)
			{
				btnLogout.Style = current.SidebarIsLight
					? (Style)FindResource("AdminLogoutBtnLight")
					: (Style)FindResource("AdminLogoutBtn");
			}

			if (CboAdminTheme != null && CboAdminTheme.SelectedItem != current)
			{
				_applyingTheme = true;
				try { CboAdminTheme.SelectedItem = current; }
				finally { _applyingTheme = false; }
			}
		}
		catch
		{
		}
	}

	private void CboAdminTheme_SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		// Si el cambio lo hicimos nosotros desde ApplyAdminTheme/constructor,
		// no reaccionar — sólo procesar cambios disparados por el usuario.
		if (_applyingTheme) return;

		if (CboAdminTheme.SelectedItem is LuminaTheme luminaTheme)
		{
			ThemeManager.SetCurrent(luminaTheme.Id);
		}
	}

	// ============================================================
	//   NOTIFICACIONES DEL ADMIN
	// ------------------------------------------------------------
	//   Las "notificaciones" del admin se construyen a partir de
	//   observaciones con categoría "Solicitud de Plan" (lo que
	//   genera el estudiante cuando pide cambio de plan).
	//   Si más adelante hay otros tipos de notificaciones para el
	//   admin, se agregan filtros aquí.
	// ============================================================

	private List<AdminNotificacionVM> _notifPendientes = new();

	private async Task RefrescarNotificacionesAsync()
	{
		try
		{
			var todas = await DatabaseHelper.GetTodasObservacionesAsync();
			_notifPendientes = todas
				.Where(o => o.Categoria == "Solicitud de Plan")
				.OrderByDescending(o => o.Fecha)
				.Take(20)
				.Select(o => new AdminNotificacionVM
				{
					Icono = "💎",
					Titulo = "Solicitud de cambio de plan",
					Descripcion = o.Descripcion,
					Fecha = o.Fecha,
					IdEstudiante = o.IdEstudiante
				})
				.ToList();

			ListaNotificaciones.ItemsSource = _notifPendientes;

			// Mostrar/ocultar el mensaje "sin notificaciones" y el badge
			bool hay = _notifPendientes.Count > 0;
			TxtSinNotif.Visibility = hay ? Visibility.Collapsed : Visibility.Visible;
			BadgeNotif.Visibility  = hay ? Visibility.Visible : Visibility.Collapsed;
			TxtBadgeNotif.Text = _notifPendientes.Count > 9 ? "9+" : _notifPendientes.Count.ToString();
		}
		catch
		{
			// Si falla la consulta, no romper la UI; sólo dejamos la lista vacía.
			ListaNotificaciones.ItemsSource = null;
			TxtSinNotif.Visibility = Visibility.Visible;
			BadgeNotif.Visibility = Visibility.Collapsed;
		}
	}

	private async void BtnNotificaciones_Click(object sender, RoutedEventArgs e)
	{
		// Refresca al abrir para que siempre vea lo último
		await RefrescarNotificacionesAsync();
		PopupNotificaciones.IsOpen = !PopupNotificaciones.IsOpen;
	}

	private void BtnCerrarNotif_Click(object sender, RoutedEventArgs e)
	{
		PopupNotificaciones.IsOpen = false;
	}

	private async void BtnNotifItem_Click(object sender, RoutedEventArgs e)
	{
		// Al hacer click en una notificación, navegamos al panel de Observaciones
		// (donde el admin puede ver el detalle y resolver la solicitud).
		PopupNotificaciones.IsOpen = false;

		try
		{
			OcultarPaneles();
			PanelObservaciones.Visibility = Visibility.Visible;
			BtnMenuObs.IsChecked = true;
			TxtHeaderTitulo.Text = "Registro de Observaciones";

			// Asegurar que la lista de observaciones esté cargada
			List<Observacion> obs = await DatabaseHelper.GetTodasObservacionesAsync();
			ListaObservaciones.ItemsSource = obs.Select(o => new ObservacionViewModel(o)).ToList();
		}
		catch
		{
			// silenciar — si algo falla, al menos el popup se cerró
		}
	}

	// ============================================================
	//   CATÁLOGO DE ACTIVIDADES (CRUD admin)
	// ============================================================

	private const string PlaceholderBuscarAct = "Buscar actividad...";

	private async void CargarCatalogoAsync()
	{
		try
		{
			TxtHeaderTitulo.Text = "Catálogo de Actividades";
			var mapTipos = (await DatabaseHelper.GetTiposActividadAsync()).ToDictionary(t => t.Id, t => t.Nombre);
			var mapAreas = (await DatabaseHelper.GetAreasParaCatalogoAsync()).ToDictionary(a => a.Id, a => a.Nombre);
			var mapNivs  = (await DatabaseHelper.GetNivelesDificultadAsync()).ToDictionary(n => n.Id, n => n.Nombre);
			var statsActs = await DatabaseHelper.GetEstadisticasActividadesDetalleAsync();

			string? filtro = (TxtBuscarActividad.Text == PlaceholderBuscarAct || string.IsNullOrWhiteSpace(TxtBuscarActividad.Text))
				? null : TxtBuscarActividad.Text.Trim();
			var lista = await DatabaseHelper.GetActividadesAdminAsync(filtro);

			var vms = lista.Select(a => {
				var (jugadas, puntProm) = statsActs.TryGetValue(a.Id, out var s) ? s : (0, (int?)null);
				return new CatalogoActividadVM(a, mapTipos, mapAreas, mapNivs, jugadas, puntProm);
			}).ToList();
			ListaCatalogoActividades.ItemsSource = vms;
			TxtSinActividades.Visibility = vms.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
		}
		catch (Exception ex)
		{
			LuminaDialog.Error("Error cargando catálogo: " + ex.Message);
		}
	}

	private void BtnNuevaActividad_Click(object sender, RoutedEventArgs e)
	{
		var dlg = new EditarActividadDialog();
		dlg.Owner = this;
		if (dlg.ShowDialog() == true) CargarCatalogoAsync();
	}

	private void BtnEditarActividad_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button btn && btn.Tag is int id)
		{
			var dlg = new EditarActividadDialog(id);
			dlg.Owner = this;
			if (dlg.ShowDialog() == true) CargarCatalogoAsync();
		}
	}

	private async void BtnToggleActividad_Click(object sender, RoutedEventArgs e)
	{
		if (sender is Button btn && btn.Tag is int id && btn.DataContext is CatalogoActividadVM vm)
		{
			try
			{
				await DatabaseHelper.ToggleActividadActivaAsync(id, !vm.Activo);
				CargarCatalogoAsync();
			}
			catch (Exception ex)
			{
				LuminaDialog.Error("Error: " + ex.Message);
			}
		}
	}

	private void TxtBuscarActividad_GotFocus(object sender, RoutedEventArgs e)
	{
		if (TxtBuscarActividad.Text == PlaceholderBuscarAct)
		{
			TxtBuscarActividad.Text = "";
			TxtBuscarActividad.Foreground = (System.Windows.Media.Brush)FindResource("AdminMainTextBrush");
		}
	}

	private void TxtBuscarActividad_LostFocus(object sender, RoutedEventArgs e)
	{
		if (string.IsNullOrWhiteSpace(TxtBuscarActividad.Text))
		{
			TxtBuscarActividad.Text = PlaceholderBuscarAct;
			TxtBuscarActividad.Foreground = (System.Windows.Media.Brush)FindResource("AdminSecondaryTextBrush");
		}
	}

	private void TxtBuscarActividad_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
	{
		if (!IsLoaded) return;
		if (TxtBuscarActividad.Text == PlaceholderBuscarAct) return;
		// Debounce mínimo: solo si el panel está visible
		if (PanelCatalogo != null && PanelCatalogo.Visibility == Visibility.Visible)
			CargarCatalogoAsync();
	}

	private async void BtnCrearRespaldo_Click(object sender, RoutedEventArgs e)
	{
		var btn = (System.Windows.Controls.Button)sender;
		var dlg = new Microsoft.Win32.SaveFileDialog
		{
			Title = "Guardar respaldo de base de datos",
			Filter = "Archivo de respaldo SQL Server (*.bak)|*.bak",
			FileName = $"LuminaKids_backup_{DateTime.Now:yyyyMMdd_HHmmss}.bak",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
		};
		if (dlg.ShowDialog() != true) return;

		string originalContent = btn.Content?.ToString() ?? "";
		try
		{
			btn.IsEnabled = false;
			btn.Content = "⏳  Generando respaldo...";
			await DatabaseHelper.BackupDatabaseAsync(dlg.FileName);
			LuminaDialog.Success($"Respaldo creado exitosamente:\n{dlg.FileName}", "Respaldo Completo");
		}
		catch (Exception ex)
		{
			LuminaDialog.Error($"Error al crear el respaldo:\n{ex.Message}");
		}
		finally
		{
			btn.IsEnabled = true;
			btn.Content = originalContent;
		}
	}
}

// ============================================================
//   ViewModel para items del catálogo de actividades
// ============================================================
public class CatalogoActividadVM
{
	public int Id { get; }
	public string Nombre { get; }
	public string Icono { get; }
	public string DescripcionCorta { get; }
	public string NombreArea { get; }
	public string NombreTipo { get; }
	public string NombreNivel { get; }
	public bool Activo { get; }
	public int Jugadas { get; }
	public string JugadasStr => Jugadas > 0 ? Jugadas.ToString() : "—";
	public string PuntajePromStr { get; }
	public string TextoEstado => Activo ? "Activa" : "Inactiva";
	public string TextoToggle => Activo ? "⏸ Desactivar" : "▶ Activar";
	public System.Windows.Media.Brush ColorEstado => Activo
		? (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#27AE60")!
		: (System.Windows.Media.Brush)new System.Windows.Media.BrushConverter().ConvertFrom("#999")!;

	public CatalogoActividadVM(ActividadDetalle a,
		System.Collections.Generic.Dictionary<int, string> tipos,
		System.Collections.Generic.Dictionary<int, string> areas,
		System.Collections.Generic.Dictionary<int, string> niveles,
		int jugadas, int? puntajeProm)
	{
		Id = a.Id;
		Nombre = a.Nombre;
		Icono = string.IsNullOrEmpty(a.Icono) ? "📘" : a.Icono!;
		DescripcionCorta = a.Descripcion ?? "";
		NombreArea = areas.TryGetValue(a.IdArea, out var na) ? na : "?";
		NombreTipo = tipos.TryGetValue(a.IdTipo, out var nt) ? nt : "?";
		NombreNivel = niveles.TryGetValue(a.IdNivel, out var nn) ? nn : "?";
		Activo = a.Activo;
		Jugadas = jugadas;
		PuntajePromStr = puntajeProm.HasValue ? $"{puntajeProm}%" : "—";
	}
}

// ============================================================
//   ViewModel para items de la campana de notificaciones
// ============================================================
public class AdminNotificacionVM
{
	public string Icono { get; set; } = "";
	public string Titulo { get; set; } = "";
	public string Descripcion { get; set; } = "";
	public DateTime Fecha { get; set; }
	public int IdEstudiante { get; set; }
	public string FechaStr => Fecha.ToString("dd MMM yyyy · HH:mm");

}

// ============================================================
//   ViewModels para los reportes visuales
// ============================================================

public class DistribucionPlanVM
{
	public string NombrePlan { get; set; } = "";
	public double BarWidth { get; set; }
	public string CountStr { get; set; } = "";
	public System.Windows.Media.Brush ColorBarra { get; set; } = System.Windows.Media.Brushes.Gray;
}

public class RiesgoVM
{
	public string Nombre { get; set; } = "";
	public string Motivo { get; set; } = "";
	public string DiasInactivo { get; set; } = "";
}