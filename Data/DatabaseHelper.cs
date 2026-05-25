using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using LuminaKids.Models;
using LuminaKids.Helpers;

namespace LuminaKids.Data
{
    public static class DatabaseHelper
    {
        private static bool _avatarColumnSizeEnsured = false;
        private static readonly object _dbLock = new object();

        public static SqlConnection GetConnection()
        {
            if (!_avatarColumnSizeEnsured)
            {
                lock (_dbLock)
                {
                    if (!_avatarColumnSizeEnsured)
                    {
                        _avatarColumnSizeEnsured = true;
                        EnsureAvatarActualColumnSize();
                    }
                }
            }
            return new SqlConnection(AppConfig.ConnStr);
        }

        static DatabaseHelper()
        {
        }

        private static void EnsureAvatarActualColumnSize()
        {
            try
            {
                using var conn = new SqlConnection(AppConfig.ConnStr);
                conn.Open();
                using (var cmd = new SqlCommand("IF COL_LENGTH('PerfilEstudiante','avatar_actual') IS NOT NULL ALTER TABLE PerfilEstudiante ALTER COLUMN avatar_actual NVARCHAR(100) NULL;", conn))
                {
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand("IF COL_LENGTH('Usuario','grado_escolar') IS NULL ALTER TABLE Usuario ADD grado_escolar INT NULL;", conn))
                {
                    cmd.ExecuteNonQuery();
                }
                using (var cmd = new SqlCommand("IF COL_LENGTH('Usuario','correo_padre') IS NULL ALTER TABLE Usuario ADD correo_padre NVARCHAR(150) NULL;", conn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Asegurar que exista la tabla EventoGlobal (para evitar el crash al guardar actividad)
                using (var cmd = new SqlCommand(@"
                    IF OBJECT_ID('EventoGlobal', 'U') IS NULL
                    BEGIN
                        CREATE TABLE EventoGlobal (
                            id_evento INT IDENTITY(1,1) PRIMARY KEY,
                            nombre NVARCHAR(100) NOT NULL,
                            multiplicador DECIMAL(3,1) NOT NULL DEFAULT 1.0,
                            activo BIT DEFAULT 1,
                            fecha_inicio DATETIME NOT NULL,
                            fecha_fin DATETIME NOT NULL
                        );
                    END", conn))
                {
                    cmd.ExecuteNonQuery();
                }

                // Sincronizar todos los temas estáticos de ThemeManager en la base de datos
                SyncThemesWithDatabase(conn);
            }
            catch { /* Gracefully ignore if database is not ready or columns already altered */ }
        }

        private static void SyncThemesWithDatabase(SqlConnection conn)
        {
            try
            {
                foreach (var theme in LuminaKids.Themes.ThemeManager.Themes.Values)
                {
                    using (var cmdCheck = new SqlCommand("SELECT COUNT(*) FROM TiendaRecompensa WHERE categoria = 'tema' AND valor = @valor", conn))
                    {
                        cmdCheck.Parameters.AddWithValue("@valor", theme.Id);
                        int count = (int)cmdCheck.ExecuteScalar();
                        if (count > 0)
                        {
                            using (var cmdUpdate = new SqlCommand(@"
                                UPDATE TiendaRecompensa 
                                SET nombre = @nombre, descripcion = @descripcion, icono = @icono, costo_sp = @costo_sp, activo = 1 
                                WHERE categoria = 'tema' AND valor = @valor", conn))
                            {
                                cmdUpdate.Parameters.AddWithValue("@nombre", theme.DisplayName);
                                cmdUpdate.Parameters.AddWithValue("@descripcion", theme.Descripcion);
                                cmdUpdate.Parameters.AddWithValue("@icono", theme.Icono);
                                cmdUpdate.Parameters.AddWithValue("@costo_sp", theme.CostoSp);
                                cmdUpdate.Parameters.AddWithValue("@valor", theme.Id);
                                cmdUpdate.ExecuteNonQuery();
                            }
                        }
                        else
                        {
                            using (var cmdInsert = new SqlCommand(@"
                                INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor, activo) 
                                VALUES (@nombre, @descripcion, @icono, 'tema', @costo_sp, @valor, 1)", conn))
                            {
                                cmdInsert.Parameters.AddWithValue("@nombre", theme.DisplayName);
                                cmdInsert.Parameters.AddWithValue("@descripcion", theme.Descripcion);
                                cmdInsert.Parameters.AddWithValue("@icono", theme.Icono);
                                cmdInsert.Parameters.AddWithValue("@costo_sp", theme.CostoSp);
                                cmdInsert.Parameters.AddWithValue("@valor", theme.Id);
                                cmdInsert.ExecuteNonQuery();
                            }
                        }
                    }
                }
            }
            catch { /* Ignore theme sync errors gracefully */ }
        }

        // Emoji stored in VARCHAR columns come back as Latin-1 garbled bytes (e.g. "âž—" instead of "➗").
        // This re-encodes them: Latin-1 bytes → UTF-8 string. If the string was already proper Unicode,
        // the byte count won't shrink and we return it unchanged.
        private static string SafeIcon(string? raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            try
            {
                byte[] bytes = System.Text.Encoding.GetEncoding(1252).GetBytes(raw);
                string decoded = System.Text.Encoding.UTF8.GetString(bytes);
                return decoded.Length < raw.Length ? decoded : raw;
            }
            catch { return raw; }
        }

        // ===== LOGIN =====
        public static async Task<Usuario?> ValidarLoginAsync(string usuario, string contrasena, string rol)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();

            // Estrategia con hash:
            //  1) Buscamos al usuario por nombre + rol (NO por contraseña, eso no funciona con hash).
            //  2) Leemos el campo 'contrasena' del registro.
            //  3) Llamamos a PasswordHasher.Verify() que soporta tanto hash nuevo como texto plano legacy.
            //  4) Si verifica y la contraseña estaba en texto plano, hacemos UPGRADE silencioso a hash.
            //     El usuario nunca nota nada.
            var sql = @"SELECT u.id_usuario, u.nombre, u.apellido, u.usuario, u.correo, u.rol,
                       c.nombre AS condicion, p.nombre AS plan_nombre,
                       ISNULL(u.pagado, 0) AS pagado, ISNULL(p.precio, 0) AS precio,
                       u.contrasena, u.grado_escolar, u.correo_padre
                FROM Usuario u
                LEFT JOIN Condicion c ON c.id_condicion = u.id_condicion
                LEFT JOIN Planes p ON p.id_plan = u.id_plan
                WHERE u.usuario = @usuario AND u.rol = @rol AND u.activo = 1";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@usuario", usuario);
            cmd.Parameters.AddWithValue("@rol", rol);

            int idUsuario;
            string? storedPwd;
            Usuario? u;

            await using (var r = await cmd.ExecuteReaderAsync())
            {
                if (!await r.ReadAsync()) return null;

                idUsuario = r.GetInt32(0);
                storedPwd = r.IsDBNull(10) ? null : r.GetString(10);

                u = new Usuario
                {
                    Id = idUsuario,
                    Nombre = r.GetString(1),
                    Apellido = r.GetString(2),
                    NombreUsuario = r.GetString(3),
                    Correo = r.IsDBNull(4) ? "" : r.GetString(4),
                    Rol = r.GetString(5),
                    Condicion = r.IsDBNull(6) ? null : r.GetString(6),
                    Plan = r.IsDBNull(7) ? null : r.GetString(7),
                    GradoEscolar = r.IsDBNull(11) ? null : r.GetInt32(11),
                    CorreoPadre = r.IsDBNull(12) ? null : r.GetString(12)
                };
                try { u.Pagado = !r.IsDBNull(8) && Convert.ToBoolean(r.GetValue(8)); } catch { }
                try { u.PrecioPlan = !r.IsDBNull(9) ? Convert.ToDecimal(r.GetValue(9)) : 0; } catch { }
            }

            // Verificar contraseña (acepta hash o texto plano)
            var (isValid, needsUpgrade) = LuminaKids.Helpers.PasswordHasher.Verify(contrasena, storedPwd);
            if (!isValid) return null;

            // Migración silenciosa: si era texto plano, lo subimos a hash AHORA.
            if (needsUpgrade)
            {
                try
                {
                    string newHash = LuminaKids.Helpers.PasswordHasher.Hash(contrasena);
                    var upd = new SqlCommand("UPDATE Usuario SET contrasena = @h WHERE id_usuario = @id", conn);
                    upd.Parameters.AddWithValue("@h", newHash);
                    upd.Parameters.AddWithValue("@id", idUsuario);
                    await upd.ExecuteNonQueryAsync();
                }
                catch { /* si falla, el login igual procede; reintentaremos en el próximo login */ }
            }

            return u;
        }

        // ===== REGISTRO =====
        public static async Task<int> RegistrarEstudianteAsync(string nombre, string apellido, string usuario,
            string correo, string contrasena, string condicion, string suscripcion)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_RegistrarEstudiante", conn) { CommandType = System.Data.CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@Nombre", nombre);
            cmd.Parameters.AddWithValue("@Apellido", apellido);
            cmd.Parameters.AddWithValue("@usuario", usuario);
            cmd.Parameters.AddWithValue("@correo", string.IsNullOrEmpty(correo) ? (object)DBNull.Value : correo);
            // La contraseña va hasheada a la BD desde el principio.
            cmd.Parameters.AddWithValue("@contrasena", LuminaKids.Helpers.PasswordHasher.Hash(contrasena));
            cmd.Parameters.AddWithValue("@condicion", condicion);
            cmd.Parameters.AddWithValue("@suscripcion", suscripcion);
            var pOut = cmd.Parameters.Add("@id_nuevo", System.Data.SqlDbType.Int);
            pOut.Direction = System.Data.ParameterDirection.Output;
            await cmd.ExecuteNonQueryAsync();
            return (int)pOut.Value;
        }

        // ===== MATERIAS ESTUDIANTE =====
        public static async Task GuardarMateriasEstudianteAsync(int idUsuario, List<int> idsAreas)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            // Limpiar anteriores
            await using (var delCmd = new SqlCommand("DELETE FROM MateriaEstudiante WHERE id_usuario = @id", conn))
            {
                delCmd.Parameters.AddWithValue("@id", idUsuario);
                await delCmd.ExecuteNonQueryAsync();
            }
            foreach (var idArea in idsAreas)
            {
                await using var cmd = new SqlCommand("INSERT INTO MateriaEstudiante (id_usuario, id_area) VALUES (@id, @area)", conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                cmd.Parameters.AddWithValue("@area", idArea);
                await cmd.ExecuteNonQueryAsync();
            }
        }

        public static async Task<List<MateriaEstudiante>> GetMateriasEstudianteAsync(int idUsuario)
        {
            var materias = new List<MateriaEstudiante>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT me.id_materia_est, me.id_usuario, me.id_area, a.nombre, a.icono
                FROM MateriaEstudiante me JOIN AreaAprendizaje a ON a.id_area = me.id_area
                WHERE me.id_usuario = @id", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                materias.Add(new MateriaEstudiante
                {
                    Id = r.GetInt32(0), IdUsuario = r.GetInt32(1), IdArea = r.GetInt32(2),
                    NombreArea = r.GetString(3), Icono = SafeIcon(r.IsDBNull(4) ? null : r.GetString(4))
                });
            }
            return materias;
        }

        // ===== PERFIL =====
        public static async Task<PerfilEstudiante?> GetPerfilEstudianteAsync(int idUsuario)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();

            // Try with new columns first, fallback to old schema
            string sql;
            bool useNewCols = true;
            try
            {
                var testCmd = new SqlCommand("SELECT COL_LENGTH('PerfilEstudiante','puntos_historicos')", conn);
                var result = await testCmd.ExecuteScalarAsync();
                useNewCols = result != null && result != DBNull.Value;
            }
            catch { useNewCols = false; }

            if (useNewCols)
            {
                sql = @"SELECT ISNULL(star_points,0), ISNULL(experiencia_xp,0), ISNULL(nivel_actual,1), ISNULL(racha_dias,0), ultima_actividad,
                    ISNULL(puntos_historicos,0), avatar_actual, titulo_actual, tema_color,
                    ISNULL(nivel_mascota, 1), ISNULL(tipo_mascota, 'Dragon')
                    FROM PerfilEstudiante WHERE id_usuario = @id";
            }
            else
            {
                sql = @"SELECT ISNULL(star_points,0), ISNULL(experiencia_xp,0), ISNULL(nivel_actual,1), ISNULL(racha_dias,0), ultima_actividad
                    FROM PerfilEstudiante WHERE id_usuario = @id";
            }

            var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                var perfil = new PerfilEstudiante
                {
                    IdUsuario = idUsuario,
                    StarPoints = r.GetInt32(0), ExperienciaXp = r.GetInt32(1),
                    NivelActual = r.GetInt32(2), RachaDias = r.GetInt32(3),
                    UltimaActividad = r.IsDBNull(4) ? null : r.GetDateTime(4)
                };
                if (useNewCols)
                {
                    perfil.PuntosHistoricos = r.GetInt32(5);
                    perfil.AvatarActual = r.IsDBNull(6) ? null : r.GetString(6);
                    perfil.TituloActual = r.IsDBNull(7) ? null : r.GetString(7);
                    perfil.TemaColor = r.IsDBNull(8) ? null : r.GetString(8);
                    perfil.TipoMascota = r.IsDBNull(10) ? "Dragon" : r.GetString(10);
                }
                else
                {
                    perfil.PuntosHistoricos = perfil.StarPoints;
                    perfil.TipoMascota = "Dragon";
                }
                return perfil;
            }
            return null;
        }

        // ===== AREAS =====
        public static async Task<List<AreaAprendizaje>> GetAreasAprendizajeAsync()
        {
            var areas = new List<AreaAprendizaje>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("SELECT id_area, nombre, icono, color_hex FROM AreaAprendizaje", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                areas.Add(new AreaAprendizaje
                {
                    Id = r.GetInt32(0), Nombre = r.GetString(1),
                    Icono = SafeIcon(r.IsDBNull(2) ? null : r.GetString(2)),
                    ColorHex = r.IsDBNull(3) ? null : r.GetString(3)
                });
            }
            return areas;
        }

        // ===== ACTIVIDADES =====
        public static async Task<List<Actividad>> GetActividadesAsync(int? idArea = null, string? nivel = null)
        {
            var list = new List<Actividad>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT a.id_actividad, ta.nombre, ar.nombre, ar.id_area, nd.nombre, a.nombre, a.descripcion, a.icono, a.puntos_base, a.xp_base, a.tiempo_seg
                FROM Actividad a JOIN TipoActividad ta ON ta.id_tipo = a.id_tipo
                JOIN AreaAprendizaje ar ON ar.id_area = a.id_area
                JOIN NivelDificultad nd ON nd.id_nivel = a.id_nivel WHERE a.activo = 1";
            if (idArea.HasValue) sql += " AND a.id_area = @idArea";
            if (!string.IsNullOrEmpty(nivel)) sql += " AND nd.nombre = @nivel";

            var cmd = new SqlCommand(sql, conn);
            if (idArea.HasValue) cmd.Parameters.AddWithValue("@idArea", idArea.Value);
            if (!string.IsNullOrEmpty(nivel)) cmd.Parameters.AddWithValue("@nivel", nivel);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Actividad
                {
                    Id = r.GetInt32(0), Tipo = r.GetString(1), Area = r.GetString(2),
                    IdArea = r.GetInt32(3),
                    Nivel = r.GetString(4), Nombre = r.GetString(5),
                    Descripcion = r.IsDBNull(6) ? null : r.GetString(6),
                    Icono = SafeIcon(r.IsDBNull(7) ? null : r.GetString(7)),
                    PuntosBase = r.GetInt32(8), XpBase = r.GetInt32(9),
                    TiempoSegundos = r.IsDBNull(10) ? null : r.GetInt32(10)
                });
            }
            return list;
        }

        public static async Task<List<Actividad>> GetActividadesPorMateriasAsync(int idUsuario, int? idAreaFilter = null)
        {
            var list = new List<Actividad>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT a.id_actividad, ta.nombre, ar.nombre, ar.id_area, nd.nombre, a.nombre, a.descripcion, a.icono, a.puntos_base, a.xp_base, a.tiempo_seg
                FROM Actividad a JOIN TipoActividad ta ON ta.id_tipo = a.id_tipo
                JOIN AreaAprendizaje ar ON ar.id_area = a.id_area
                JOIN NivelDificultad nd ON nd.id_nivel = a.id_nivel
                WHERE a.activo = 1 AND a.id_area IN (SELECT id_area FROM MateriaEstudiante WHERE id_usuario = @id)";
            if (idAreaFilter.HasValue) sql += " AND a.id_area = @idArea";

            var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            if (idAreaFilter.HasValue) cmd.Parameters.AddWithValue("@idArea", idAreaFilter.Value);

            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Actividad
                {
                    Id = r.GetInt32(0), Tipo = r.GetString(1), Area = r.GetString(2),
                    IdArea = r.GetInt32(3),
                    Nivel = r.GetString(4), Nombre = r.GetString(5),
                    Descripcion = r.IsDBNull(6) ? null : r.GetString(6),
                    Icono = SafeIcon(r.IsDBNull(7) ? null : r.GetString(7)),
                    PuntosBase = r.GetInt32(8), XpBase = r.GetInt32(9),
                    TiempoSegundos = r.IsDBNull(10) ? null : r.GetInt32(10)
                });
            }
            return list;
        }

        // ===== COMPLETAR ACTIVIDAD =====
        public static async Task<int> CompletarActividadAsync(int idUsuario, int idActividad, int puntaje, int? tiempoUsado)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_CompletarActividad", conn) { CommandType = System.Data.CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@id_usuario", idUsuario);
            cmd.Parameters.AddWithValue("@id_actividad", idActividad);
            cmd.Parameters.AddWithValue("@puntaje", puntaje);
            cmd.Parameters.AddWithValue("@tiempo_usado_seg", tiempoUsado ?? (object)DBNull.Value);
            var pPuntos = cmd.Parameters.Add("@puntos", System.Data.SqlDbType.Int);
            pPuntos.Direction = System.Data.ParameterDirection.Output;
            var pXp = cmd.Parameters.Add("@xp", System.Data.SqlDbType.Int);
            pXp.Direction = System.Data.ParameterDirection.Output;
            await cmd.ExecuteNonQueryAsync();
            return (int)pPuntos.Value;
        }

        // ===== LOGROS =====
        public static async Task<List<Logro>> GetLogrosEstudianteAsync(int idUsuario)
        {
            var list = new List<Logro>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT l.id_logro, cl.nombre, l.nombre, l.descripcion, l.icono, l.puntos_reward, ISNULL(l.es_secreto, 0)
                FROM LogroEstudiante le JOIN Logro l ON l.id_logro = le.id_logro
                JOIN CategoriaLogro cl ON cl.id_categoria = l.id_categoria
                WHERE le.id_usuario = @id ORDER BY le.fecha_obtenido DESC", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Logro { Id = r.GetInt32(0), Categoria = r.GetString(1), Nombre = r.GetString(2),
                    Descripcion = r.IsDBNull(3) ? null : r.GetString(3), Icono = SafeIcon(r.IsDBNull(4) ? null : r.GetString(4)),
                    PuntosReward = r.GetInt32(5), EsSecreto = r.GetBoolean(6) });
            }
            return list;
        }

        public static async Task<List<Logro>> GetTodosLogrosAsync()
        {
            var list = new List<Logro>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT l.id_logro, cl.nombre, l.nombre, l.descripcion, l.icono, l.puntos_reward, ISNULL(l.es_secreto, 0)
                FROM Logro l JOIN CategoriaLogro cl ON cl.id_categoria = l.id_categoria", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Logro { Id = r.GetInt32(0), Categoria = r.GetString(1), Nombre = r.GetString(2),
                    Descripcion = r.IsDBNull(3) ? null : r.GetString(3), Icono = SafeIcon(r.IsDBNull(4) ? null : r.GetString(4)),
                    PuntosReward = r.GetInt32(5), EsSecreto = r.GetBoolean(6) });
            }
            return list;
        }

        public static async Task OtorgarLogroSecretoAsync(int idUsuario, string nombreLogro)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var sql = @"
                    DECLARE @idLogro INT;
                    SELECT @idLogro = id_logro FROM Logro WHERE nombre = @nombre;
                    
                    IF @idLogro IS NOT NULL AND NOT EXISTS (SELECT 1 FROM LogroEstudiante WHERE id_usuario = @idUsuario AND id_logro = @idLogro)
                    BEGIN
                        INSERT INTO LogroEstudiante (id_usuario, id_logro, fecha_obtenido) VALUES (@idUsuario, @idLogro, GETDATE());
                        
                        -- Add reward points
                        DECLARE @pts INT;
                        SELECT @pts = puntos_reward FROM Logro WHERE id_logro = @idLogro;
                        UPDATE PerfilEstudiante SET star_points = star_points + @pts, puntos_historicos = puntos_historicos + @pts WHERE id_usuario = @idUsuario;
                    END";
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@idUsuario", idUsuario);
                cmd.Parameters.AddWithValue("@nombre", nombreLogro);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { /* Ignorar errores de logros secretos */ }
        }

        // ===== XP POR AREA =====
        public static async Task<List<XpPorArea>> GetXpPorAreaAsync(int idUsuario)
        {
            var list = new List<XpPorArea>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT xa.id_xp_area, xa.id_usuario, xa.id_area, ar.nombre, ar.icono, xa.experiencia
                FROM XpPorArea xa JOIN AreaAprendizaje ar ON ar.id_area = xa.id_area
                WHERE xa.id_usuario = @id ORDER BY xa.experiencia DESC", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new XpPorArea { Id = r.GetInt32(0), IdUsuario = r.GetInt32(1), IdArea = r.GetInt32(2),
                    Area = r.GetString(3), Icono = SafeIcon(r.IsDBNull(4) ? null : r.GetString(4)), Experiencia = r.GetInt32(5) });
            }
            return list;
        }

        // ===== HISTORIAL =====
        public static async Task<List<HistorialActividad>> GetHistorialRecienteAsync(int idUsuario, int top = 5)
        {
            var list = new List<HistorialActividad>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand($@"SELECT TOP ({top}) ha.id_historial, ha.id_usuario, ha.id_actividad, ha.fecha_realizada,
                ha.puntos_ganados, ha.xp_ganado, ha.puntaje, ha.completada, ha.tiempo_usado_seg, a.nombre
                FROM HistorialActividad ha JOIN Actividad a ON a.id_actividad = ha.id_actividad
                WHERE ha.id_usuario = @id ORDER BY ha.fecha_realizada DESC", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new HistorialActividad
                {
                    Id = r.GetInt32(0), IdUsuario = r.GetInt32(1), IdActividad = r.GetInt32(2),
                    FechaRealizada = r.GetDateTime(3), PuntosGanados = r.GetInt32(4), XpGanado = r.GetInt32(5),
                    Puntaje = r.IsDBNull(6) ? null : r.GetInt32(6), Completada = r.GetBoolean(7),
                    TiempoUsadoSeg = r.IsDBNull(8) ? null : r.GetInt32(8), Nombre = r.GetString(9)
                });
            }
            return list;
        }

        public static async Task<HistorialActividad?> GetUltimaActividadAsync(int idUsuario)
        {
            var list = await GetHistorialRecienteAsync(idUsuario, 1);
            return list.FirstOrDefault();
        }

        // ===== ESTUDIANTES (ADMIN) =====
        public static async Task<List<Usuario>> GetEstudiantesAsync()
        {
            var list = new List<Usuario>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT u.id_usuario, u.nombre, u.apellido, u.usuario, u.correo, c.nombre, p.nombre,
                ISNULL(u.pagado,0), ISNULL(p.precio,0)
                FROM Usuario u LEFT JOIN Condicion c ON c.id_condicion = u.id_condicion
                LEFT JOIN Planes p ON p.id_plan = u.id_plan
                WHERE u.rol = 'estudiante' AND u.activo = 1 ORDER BY u.fecha_reg DESC", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Usuario { Id = r.GetInt32(0), Nombre = r.GetString(1), Apellido = r.GetString(2),
                    NombreUsuario = r.GetString(3), Correo = r.IsDBNull(4) ? "" : r.GetString(4),
                    Condicion = r.IsDBNull(5) ? null : r.GetString(5), Plan = r.IsDBNull(6) ? null : r.GetString(6),
                    Pagado = r.GetBoolean(7), PrecioPlan = r.GetDecimal(8) });
            }
            return list;
        }

        // ===== OBSERVACIONES =====
        public static async Task<List<Observacion>> GetObservacionesEstudianteAsync(int idEstudiante)
        {
            var list = new List<Observacion>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT o.id_observacion, o.id_estudiante, o.id_admin,
                u_admin.nombre + ' ' + u_admin.apellido, o.observacion, o.fecha, o.categoria
                FROM Observacion o JOIN Usuario u_admin ON u_admin.id_usuario = o.id_admin
                WHERE o.id_estudiante = @id ORDER BY o.fecha DESC", conn);
            cmd.Parameters.AddWithValue("@id", idEstudiante);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Observacion { Id = r.GetInt32(0), IdEstudiante = r.GetInt32(1), IdAdmin = r.GetInt32(2),
                    NombreAdmin = r.GetString(3), Descripcion = r.GetString(4), Fecha = r.GetDateTime(5),
                    Categoria = r.IsDBNull(6) ? null : r.GetString(6) });
            }
            return list;
        }

        public static async Task<List<Observacion>> GetTodasObservacionesAsync()
        {
            var list = new List<Observacion>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT o.id_observacion, o.id_estudiante, o.id_admin,
                u_est.nombre + ' ' + u_est.apellido,
                u_admin.nombre + ' ' + u_admin.apellido, o.observacion, o.fecha, o.categoria
                FROM Observacion o JOIN Usuario u_admin ON u_admin.id_usuario = o.id_admin
                JOIN Usuario u_est ON u_est.id_usuario = o.id_estudiante
                ORDER BY o.fecha DESC", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Observacion { Id = r.GetInt32(0), IdEstudiante = r.GetInt32(1), IdAdmin = r.GetInt32(2),
                    NombreEstudiante = r.GetString(3), NombreAdmin = r.GetString(4),
                    Descripcion = r.GetString(5), Fecha = r.GetDateTime(6),
                    Categoria = r.IsDBNull(7) ? null : r.GetString(7) });
            }
            return list;
        }

        public static async Task AgregarObservacionAsync(int idEstudiante, int idAdmin, string observacion, string? categoria)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"INSERT INTO Observacion (id_estudiante, id_admin, observacion, categoria)
                VALUES (@idEstudiante, @idAdmin, @obs, @cat)", conn);
            cmd.Parameters.AddWithValue("@idEstudiante", idEstudiante);
            cmd.Parameters.AddWithValue("@idAdmin", idAdmin);
            cmd.Parameters.AddWithValue("@obs", observacion);
            cmd.Parameters.AddWithValue("@cat", categoria ?? (object)DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== ESTADÍSTICAS ADMIN =====
        public static async Task<(int total, int activos, int totalPuntos)> GetEstadisticasGeneralesAsync()
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var total = (int)(await new SqlCommand("SELECT COUNT(*) FROM Usuario WHERE rol = 'estudiante' AND activo = 1", conn).ExecuteScalarAsync() ?? 0);
            var activos = (int)(await new SqlCommand(@"SELECT COUNT(DISTINCT id_usuario) FROM HistorialActividad
                WHERE fecha_realizada >= DATEADD(day, -7, GETDATE())", conn).ExecuteScalarAsync() ?? 0);
            var totalPuntos = (int)(await new SqlCommand("SELECT ISNULL(SUM(star_points),0) FROM PerfilEstudiante", conn).ExecuteScalarAsync() ?? 0);
            return (total, activos, totalPuntos);
        }

        public static async Task<Dictionary<string, int>> GetEstadisticasActividadesAsync()
        {
            var stats = new Dictionary<string, int>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT ar.nombre, COUNT(ha.id_historial)
                FROM HistorialActividad ha JOIN Actividad a ON a.id_actividad = ha.id_actividad
                JOIN AreaAprendizaje ar ON ar.id_area = a.id_area GROUP BY ar.nombre", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) stats[r.GetString(0)] = r.GetInt32(1);
            return stats;
        }

        public static async Task<Dictionary<int, (int jugadas, int? puntajeProm)>> GetEstadisticasActividadesDetalleAsync()
        {
            var stats = new Dictionary<int, (int, int?)>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT id_actividad, COUNT(*) as jugadas,
                CASE WHEN COUNT(puntaje) > 0 THEN CAST(AVG(CAST(puntaje AS FLOAT)) AS INT) ELSE NULL END
                FROM HistorialActividad GROUP BY id_actividad", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                stats[r.GetInt32(0)] = (r.GetInt32(1), r.IsDBNull(2) ? null : r.GetInt32(2));
            return stats;
        }

        // ===== RECUPERAR CONTRASEÑA =====
        public static async Task<(string? codigo, string? nombre)> SolicitarRecuperacionAsync(string correoOUsuario)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_RecuperarContrasena", conn) { CommandType = System.Data.CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@correo_o_usuario", correoOUsuario);
            var pCodigo = cmd.Parameters.Add("@codigo", System.Data.SqlDbType.NVarChar, 10);
            pCodigo.Direction = System.Data.ParameterDirection.Output;
            var pNombre = cmd.Parameters.Add("@nombre_usuario", System.Data.SqlDbType.NVarChar, 100);
            pNombre.Direction = System.Data.ParameterDirection.Output;
            await cmd.ExecuteNonQueryAsync();
            var codigo = pCodigo.Value == DBNull.Value ? null : (string?)pCodigo.Value;
            var nombre = pNombre.Value == DBNull.Value ? null : (string?)pNombre.Value;
            return (codigo, nombre);
        }

        public static async Task<bool> ValidarCodigoYCambiarContrasenaAsync(string codigo, string nuevaContrasena)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT r.id_recuperacion, r.id_usuario FROM RecuperacionContrasena r
                WHERE r.codigo = @codigo AND r.usado = 0 AND r.fecha_expiracion > GETDATE()", conn);
            cmd.Parameters.AddWithValue("@codigo", codigo);
            await using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return false;
            int idRec = r.GetInt32(0), idUsuario = r.GetInt32(1);
            r.Close();

            await using var updUser = new SqlCommand("UPDATE Usuario SET contrasena = @pass WHERE id_usuario = @id", conn);
            updUser.Parameters.AddWithValue("@pass", LuminaKids.Helpers.PasswordHasher.Hash(nuevaContrasena));
            updUser.Parameters.AddWithValue("@id", idUsuario);
            await updUser.ExecuteNonQueryAsync();

            await using var updRec = new SqlCommand("UPDATE RecuperacionContrasena SET usado = 1 WHERE id_recuperacion = @id", conn);
            updRec.Parameters.AddWithValue("@id", idRec);
            await updRec.ExecuteNonQueryAsync();
            return true;
        }

        public static async Task CambiarContrasenaAsync(int idUsuario, string nuevaContrasena)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("UPDATE Usuario SET contrasena = @pass WHERE id_usuario = @id", conn);
            cmd.Parameters.AddWithValue("@pass", LuminaKids.Helpers.PasswordHasher.Hash(nuevaContrasena));
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task<bool> VerificarContrasenaAsync(int idUsuario, string contrasena)
        {
            // Igual que ValidarLogin: leer hash y verificar. Compatible con texto plano legacy.
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("SELECT contrasena FROM Usuario WHERE id_usuario = @id", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            var val = await cmd.ExecuteScalarAsync();
            if (val == null || val == DBNull.Value) return false;
            var (ok, _) = LuminaKids.Helpers.PasswordHasher.Verify(contrasena, (string)val);
            return ok;
        }

        // ===== PAGO =====
        public static async Task MarcarPagadoAsync(int idUsuario, bool pagado)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("UPDATE Usuario SET pagado = @p WHERE id_usuario = @id", conn);
            cmd.Parameters.AddWithValue("@p", pagado);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task<(int totalRecaudado, int pendientes, int becados)> GetResumenPagosAsync()
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var pendientes = (int)(await new SqlCommand(@"SELECT COUNT(*) FROM Usuario u JOIN Planes p ON p.id_plan=u.id_plan
                WHERE u.rol='estudiante' AND u.activo=1 AND p.precio>0 AND ISNULL(u.pagado,0)=0", conn).ExecuteScalarAsync() ?? 0);
            var totalRecaudado = (int)(await new SqlCommand(@"SELECT ISNULL(CAST(SUM(p.precio) AS INT),0) FROM Usuario u JOIN Planes p ON p.id_plan=u.id_plan
                WHERE u.rol='estudiante' AND u.activo=1 AND u.pagado=1 AND p.precio>0", conn).ExecuteScalarAsync() ?? 0);
            var becados = (int)(await new SqlCommand(@"SELECT COUNT(*) FROM Usuario u JOIN Planes p ON p.id_plan=u.id_plan
                WHERE u.rol='estudiante' AND u.activo=1 AND p.nombre LIKE '%Becado%'", conn).ExecuteScalarAsync() ?? 0);
            return (totalRecaudado, pendientes, becados);
        }

        // ===== HISTORIAL GLOBAL =====
        public static async Task<List<HistorialActividad>> GetHistorialGlobalAsync(int top = 50)
        {
            var list = new List<HistorialActividad>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand($@"SELECT TOP ({top}) ha.id_historial, ha.id_usuario, ha.id_actividad, ha.fecha_realizada,
                ha.puntos_ganados, ha.xp_ganado, ha.puntaje, ha.completada, ha.tiempo_usado_seg,
                a.nombre, u.nombre + ' ' + u.apellido
                FROM HistorialActividad ha JOIN Actividad a ON a.id_actividad = ha.id_actividad
                JOIN Usuario u ON u.id_usuario = ha.id_usuario
                ORDER BY ha.fecha_realizada DESC", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new HistorialActividad
                {
                    Id = r.GetInt32(0), IdUsuario = r.GetInt32(1), IdActividad = r.GetInt32(2),
                    FechaRealizada = r.GetDateTime(3), PuntosGanados = r.GetInt32(4), XpGanado = r.GetInt32(5),
                    Puntaje = r.IsDBNull(6) ? null : r.GetInt32(6), Completada = r.GetBoolean(7),
                    TiempoUsadoSeg = r.IsDBNull(8) ? null : r.GetInt32(8), Nombre = r.GetString(9)
                });
            }
            return list;
        }

        // ===== TOP ESTUDIANTES =====
        public static async Task<List<(string nombre, int puntos, string avatar)>> GetTopEstudiantesAsync(int top = 5)
        {
            var list = new List<(string, int, string)>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand($@"SELECT TOP ({top}) u.nombre + ' ' + ISNULL(u.apellido, ''), pe.star_points, ISNULL(pe.tipo_mascota, 'Dragon'), ISNULL(pe.nivel_mascota, 1), pe.avatar_actual
                FROM PerfilEstudiante pe JOIN Usuario u ON u.id_usuario = pe.id_usuario
                WHERE u.activo=1 ORDER BY pe.star_points DESC", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) 
            {
                string tipo = r.GetString(2);
                int nivel = r.GetInt32(3);
                string? avatarActual = r.IsDBNull(4) ? null : r.GetString(4);
                string avatar = !string.IsNullOrEmpty(avatarActual) 
                    ? Helpers.IconHelper.GetAvatarActualEmoji(avatarActual) 
                    : Helpers.IconHelper.GetMascotaAvatar(tipo, nivel);
                list.Add((r.GetString(0).Trim(), r.GetInt32(1), avatar));
            }
            return list;
        }

        // ===== TOP ACTIVIDADES =====
        public static async Task<List<(string nombre, int veces)>> GetTopActividadesAsync(int top = 5)
        {
            var list = new List<(string, int)>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand($@"SELECT TOP ({top}) a.nombre, COUNT(*) as cnt
                FROM HistorialActividad ha JOIN Actividad a ON a.id_actividad=ha.id_actividad
                GROUP BY a.nombre ORDER BY cnt DESC", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync()) list.Add((r.GetString(0), r.GetInt32(1)));
            return list;
        }

        // ===== DESACTIVAR ESTUDIANTE =====
        public static async Task DesactivarEstudianteAsync(int idUsuario)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("UPDATE Usuario SET activo = 0 WHERE id_usuario = @id", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== ACTUALIZAR ESTUDIANTE =====
        public static async Task ActualizarEstudianteAsync(int idUsuario, string nombre, string apellido, string condicion, string plan, bool requierePago = false, int? gradoEscolar = null, string? correoPadre = null)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"UPDATE u SET u.nombre=@n, u.apellido=@a, u.id_condicion=c.id_condicion, u.id_plan=p.id_plan, u.pagado=@pagado, u.grado_escolar=@grado, u.correo_padre=@correo
                FROM Usuario u LEFT JOIN Condicion c ON c.nombre=@cond LEFT JOIN Planes p ON p.nombre=@plan
                WHERE u.id_usuario=@id", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            cmd.Parameters.AddWithValue("@n", nombre);
            cmd.Parameters.AddWithValue("@a", apellido);
            cmd.Parameters.AddWithValue("@cond", condicion);
            cmd.Parameters.AddWithValue("@plan", plan);
            cmd.Parameters.AddWithValue("@pagado", requierePago ? 0 : 1);
            cmd.Parameters.AddWithValue("@grado", (object?)gradoEscolar ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@correo", (object?)correoPadre ?? DBNull.Value);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== ESTUDIANTES INACTIVOS =====
        public static async Task<int> GetEstudiantesInactivosCountAsync(int dias = 7)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand($@"SELECT COUNT(*) FROM PerfilEstudiante pe JOIN Usuario u ON u.id_usuario=pe.id_usuario
                WHERE u.activo=1 AND u.rol='estudiante'
                AND (pe.ultima_actividad IS NULL OR pe.ultima_actividad < DATEADD(day,-{dias},GETDATE()))", conn);
            return (int)(await cmd.ExecuteScalarAsync() ?? 0);
        }

        // ===== TIENDA DE RECOMPENSAS =====
        public static async Task<List<Recompensa>> GetRecompensasAsync(int? idUsuario = null)
        {
            var list = new List<Recompensa>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT t.id_recompensa, t.nombre, t.descripcion, t.icono, t.categoria,
                t.costo_sp, t.valor, t.activo,
                CASE WHEN @id > 0 AND EXISTS (SELECT 1 FROM RecompensaCanjeada rc WHERE rc.id_recompensa = t.id_recompensa AND rc.id_usuario = @id) THEN 1 ELSE 0 END as canjeada
                FROM TiendaRecompensa t WHERE t.activo = 1 ORDER BY t.categoria, t.costo_sp", conn);
            cmd.Parameters.AddWithValue("@id", idUsuario ?? 0);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Recompensa
                {
                    Id = r.GetInt32(0), Nombre = r.GetString(1),
                    Descripcion = r.IsDBNull(2) ? null : r.GetString(2),
                    Icono = LuminaKids.Helpers.IconHelper.GetRecompensaIcon(r.GetString(1), r.GetString(4), SafeIcon(r.IsDBNull(3) ? null : r.GetString(3))),
                    Categoria = r.GetString(4), CostoSp = r.GetInt32(5),
                    Valor = r.IsDBNull(6) ? "" : r.GetString(6),
                    Activo = r.GetBoolean(7), YaCanjeada = r.GetInt32(8) == 1
                });
            }
            return list;
        }

        public static async Task<List<Recompensa>> GetTodasRecompensasAdminAsync()
        {
            var list = new List<Recompensa>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT id_recompensa, nombre, descripcion, icono, categoria,
                costo_sp, valor, activo FROM TiendaRecompensa ORDER BY categoria, costo_sp", conn);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add(new Recompensa
                {
                    Id = r.GetInt32(0), Nombre = r.GetString(1),
                    Descripcion = r.IsDBNull(2) ? null : r.GetString(2),
                    Icono = LuminaKids.Helpers.IconHelper.GetRecompensaIcon(r.GetString(1), r.GetString(4), SafeIcon(r.IsDBNull(3) ? null : r.GetString(3))),
                    Categoria = r.GetString(4), CostoSp = r.GetInt32(5),
                    Valor = r.IsDBNull(6) ? "" : r.GetString(6),
                    Activo = r.GetBoolean(7)
                });
            }
            return list;
        }

        public static async Task<int> CanjearRecompensaAsync(int idUsuario, int idRecompensa)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_CanjearRecompensa", conn) { CommandType = System.Data.CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@id_usuario", idUsuario);
            cmd.Parameters.AddWithValue("@id_recompensa", idRecompensa);
            var pRes = cmd.Parameters.Add("@resultado", System.Data.SqlDbType.Int);
            pRes.Direction = System.Data.ParameterDirection.Output;
            await cmd.ExecuteNonQueryAsync();
            return (int)pRes.Value;
        }

        public static async Task EquiparRecompensaAsync(int idUsuario, int idRecompensa)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("sp_EquiparRecompensa", conn) { CommandType = System.Data.CommandType.StoredProcedure };
            cmd.Parameters.AddWithValue("@id_usuario", idUsuario);
            cmd.Parameters.AddWithValue("@id_recompensa", idRecompensa);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== ADMIN: GESTIÓN TIENDA =====
        public static async Task AgregarRecompensaAsync(string nombre, string descripcion, string icono, string categoria, int costoSp, string valor)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor)
                VALUES (@n, @d, @i, @c, @costo, @v)", conn);
            cmd.Parameters.AddWithValue("@n", nombre);
            cmd.Parameters.AddWithValue("@d", descripcion);
            cmd.Parameters.AddWithValue("@i", icono);
            cmd.Parameters.AddWithValue("@c", categoria);
            cmd.Parameters.AddWithValue("@costo", costoSp);
            cmd.Parameters.AddWithValue("@v", valor);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task EditarRecompensaAsync(int id, string nombre, string descripcion, string icono, int costoSp, string valor, bool activo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"UPDATE TiendaRecompensa SET nombre=@n, descripcion=@d, icono=@i, costo_sp=@costo, valor=@v, activo=@a
                WHERE id_recompensa=@id", conn);
            cmd.Parameters.AddWithValue("@id", id);
            cmd.Parameters.AddWithValue("@n", nombre);
            cmd.Parameters.AddWithValue("@d", descripcion);
            cmd.Parameters.AddWithValue("@i", icono);
            cmd.Parameters.AddWithValue("@costo", costoSp);
            cmd.Parameters.AddWithValue("@v", valor);
            cmd.Parameters.AddWithValue("@a", activo);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task EliminarRecompensaAsync(int id)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("UPDATE TiendaRecompensa SET activo = 0 WHERE id_recompensa = @id", conn);
            cmd.Parameters.AddWithValue("@id", id);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task EliminarRecompensaDefinitivamenteAsync(int id)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            await using var trans = await conn.BeginTransactionAsync();
            try
            {
                var cmd1 = new SqlCommand("DELETE FROM RecompensaCanjeada WHERE id_recompensa = @id", conn, (SqlTransaction)trans);
                cmd1.Parameters.AddWithValue("@id", id);
                await cmd1.ExecuteNonQueryAsync();

                var cmd2 = new SqlCommand("DELETE FROM TiendaRecompensa WHERE id_recompensa = @id", conn, (SqlTransaction)trans);
                cmd2.Parameters.AddWithValue("@id", id);
                await cmd2.ExecuteNonQueryAsync();

                await trans.CommitAsync();
            }
            catch
            {
                await trans.RollbackAsync();
                throw;
            }
        }

        // ===== MISIONES DIARIAS =====
        public static async Task<List<MisionEstudiante>> ObtenerOGenerarMisionesDiariasAsync(int idUsuario)
        {
            var misiones = new List<MisionEstudiante>();
            await using var conn = GetConnection();
            await conn.OpenAsync();

            var date = DateTime.Today;
            var sqlCheck = "SELECT id_mision, descripcion, tipo_objetivo, cantidad_objetivo, cantidad_actual, puntos_recompensa, completada FROM MisionEstudiante WHERE id_usuario = @id AND fecha = @fecha";
            await using var cmdCheck = new SqlCommand(sqlCheck, conn);
            cmdCheck.Parameters.AddWithValue("@id", idUsuario);
            cmdCheck.Parameters.AddWithValue("@fecha", date);

            using (var r = await cmdCheck.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    misiones.Add(new MisionEstudiante
                    {
                        Id = r.GetInt32(0), IdUsuario = idUsuario, Fecha = date,
                        Descripcion = r.GetString(1), TipoObjetivo = r.GetString(2),
                        CantidadObjetivo = r.GetInt32(3), CantidadActual = r.GetInt32(4),
                        PuntosRecompensa = r.GetInt32(5), Completada = r.GetBoolean(6)
                    });
                }
            }

            if (misiones.Count == 0)
            {
                // Generar 3 misiones nuevas
                var nuevas = new List<MisionEstudiante>
                {
                    new() { IdUsuario = idUsuario, Fecha = date, Descripcion = "Completa 2 juegos divertidos", TipoObjetivo = "Juego", CantidadObjetivo = 2, PuntosRecompensa = 30 },
                    new() { IdUsuario = idUsuario, Fecha = date, Descripcion = "Aprende con 1 tarea teórica", TipoObjetivo = "Tarea", CantidadObjetivo = 1, PuntosRecompensa = 50 },
                    new() { IdUsuario = idUsuario, Fecha = date, Descripcion = "Gana 100 puntos en total", TipoObjetivo = "Puntos", CantidadObjetivo = 100, PuntosRecompensa = 40 }
                };

                foreach (var m in nuevas)
                {
                    var sqlInsert = "INSERT INTO MisionEstudiante (id_usuario, fecha, descripcion, tipo_objetivo, cantidad_objetivo, puntos_recompensa) OUTPUT INSERTED.id_mision VALUES (@id, @f, @d, @to, @co, @pr)";
                    await using var cmdInsert = new SqlCommand(sqlInsert, conn);
                    cmdInsert.Parameters.AddWithValue("@id", m.IdUsuario);
                    cmdInsert.Parameters.AddWithValue("@f", m.Fecha);
                    cmdInsert.Parameters.AddWithValue("@d", m.Descripcion);
                    cmdInsert.Parameters.AddWithValue("@to", m.TipoObjetivo);
                    cmdInsert.Parameters.AddWithValue("@co", m.CantidadObjetivo);
                    cmdInsert.Parameters.AddWithValue("@pr", m.PuntosRecompensa);
                    m.Id = (int)(await cmdInsert.ExecuteScalarAsync() ?? 0);
                    misiones.Add(m);
                }
            }
            return misiones;
        }

        public static async Task<List<MisionEstudiante>> AvanzarMisionesAsync(int idUsuario, string tipoActividad, int puntosGanados)
        {
            var misionesCompletadas = new List<MisionEstudiante>();
            await using var conn = GetConnection();
            await conn.OpenAsync();

            var misiones = await ObtenerOGenerarMisionesDiariasAsync(idUsuario);

            // Tipos: "Juego", "Tarea", "Puntos"
            bool esJuego = tipoActividad == "Rompecabezas" || tipoActividad == "Memoria" || tipoActividad == "Motricidad" || tipoActividad == "Juego de Rol";
            bool esTarea = tipoActividad == "Calculo" || tipoActividad == "Cálculo" || tipoActividad == "Logica" || tipoActividad == "Lógica" || tipoActividad == "Lectura" || tipoActividad == "Reconocimiento emocional";

            foreach (var m in misiones.Where(x => !x.Completada))
            {
                bool progreso = false;
                if (m.TipoObjetivo == "Juego" && esJuego) { m.CantidadActual += 1; progreso = true; }
                else if (m.TipoObjetivo == "Tarea" && esTarea) { m.CantidadActual += 1; progreso = true; }
                else if (m.TipoObjetivo == "Puntos") { m.CantidadActual += puntosGanados; progreso = true; }

                if (progreso)
                {
                    if (m.CantidadActual >= m.CantidadObjetivo)
                    {
                        m.CantidadActual = m.CantidadObjetivo;
                        m.Completada = true;
                        misionesCompletadas.Add(m);
                        
                        // Dar recompensa de puntos y XP
                        int xpGanado = m.PuntosRecompensa;
                        var sqlUpdatePerfil = @"
                            UPDATE PerfilEstudiante 
                            SET star_points = star_points + @p, 
                                puntos_historicos = puntos_historicos + @p,
                                experiencia_xp = experiencia_xp + @xp,
                                nivel_actual = (experiencia_xp + @xp) / 100 + 1
                            WHERE id_usuario = @id";
                        await using var cmdPuntos = new SqlCommand(sqlUpdatePerfil, conn);
                        cmdPuntos.Parameters.AddWithValue("@p", m.PuntosRecompensa);
                        cmdPuntos.Parameters.AddWithValue("@xp", xpGanado);
                        cmdPuntos.Parameters.AddWithValue("@id", idUsuario);
                        await cmdPuntos.ExecuteNonQueryAsync();
                    }

                    var sqlUpdate = "UPDATE MisionEstudiante SET cantidad_actual = @ca, completada = @c WHERE id_mision = @id";
                    await using var cmdUpdate = new SqlCommand(sqlUpdate, conn);
                    cmdUpdate.Parameters.AddWithValue("@ca", m.CantidadActual);
                    cmdUpdate.Parameters.AddWithValue("@c", m.Completada);
                    cmdUpdate.Parameters.AddWithValue("@id", m.Id);
                    await cmdUpdate.ExecuteNonQueryAsync();
                }
            }
            return misionesCompletadas; // Retorna solo las que se completaron en esta iteración para mostrar popups
        }

        // ===== NOTIFICACIONES (REGALOS ADMIN) =====
        public static async Task EnviarNotificacionAdminAsync(int idUsuario, string mensaje, int puntosRegalo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = "INSERT INTO NotificacionEstudiante (id_usuario, mensaje, puntos_regalo) VALUES (@id, @m, @p)";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            cmd.Parameters.AddWithValue("@m", mensaje);
            cmd.Parameters.AddWithValue("@p", puntosRegalo);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== RECORDATORIO DE INACTIVIDAD =====
        // Detecta áreas que el estudiante no ha tocado en N días y le manda una
        // notificación amistosa para incentivar volver. Anti-spam: máximo 1 recordatorio
        // por área cada 5 días.
        // Devuelve cuántos recordatorios fueron creados (0 si todo está al día).
        public static async Task<int> GenerarRecordatoriosInactividadAsync(int idUsuario, int diasUmbral = 5)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();

                // Para cada área en la que el estudiante tiene XP, buscamos cuándo
                // fue la última actividad COMPLETADA en esa área.
                var sql = @"
                    SELECT a.id_area, a.nombre,
                           ISNULL(MAX(h.fecha_realizada), DATEADD(DAY, -365, GETDATE())) AS ultima_fecha
                    FROM AreaAprendizaje a
                    INNER JOIN XpPorArea xp ON xp.id_area = a.id_area AND xp.id_usuario = @id
                    LEFT JOIN Actividad act ON act.id_area = a.id_area
                    LEFT JOIN HistorialActividad h ON h.id_actividad = act.id_actividad
                                                    AND h.id_usuario = @id
                                                    AND h.completada = 1
                    GROUP BY a.id_area, a.nombre";

                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);

                var inactivas = new List<(string nombre, int dias)>();
                using (var r = await cmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                    {
                        string nombre = r.GetString(1);
                        DateTime ultima = r.GetDateTime(2);
                        int dias = (int)(DateTime.Now - ultima).TotalDays;
                        if (dias >= diasUmbral) inactivas.Add((nombre, dias));
                    }
                }
                if (inactivas.Count == 0) return 0;

                // Anti-spam: no creamos otro recordatorio del mismo tipo si ya hay
                // uno en las últimas 24h (chequeamos por prefijo del mensaje).
                int creadas = 0;
                foreach (var (nombre, dias) in inactivas)
                {
                    string marcador = $"[recordatorio:{nombre}]";
                    var chk = new SqlCommand(@"SELECT COUNT(*) FROM NotificacionEstudiante
                        WHERE id_usuario = @id AND mensaje LIKE @prefix
                          AND fecha > DATEADD(DAY, -5, GETDATE())", conn);
                    chk.Parameters.AddWithValue("@id", idUsuario);
                    chk.Parameters.AddWithValue("@prefix", "%" + marcador + "%");
                    int existing = (int)(await chk.ExecuteScalarAsync() ?? 0);
                    if (existing > 0) continue;

                    // Mensaje amistoso, varía un poco según los días.
                    string emoji = nombre.ToLowerInvariant() switch
                    {
                        var n when n.Contains("matem") => "🔢",
                        var n when n.Contains("lectur") || n.Contains("lengu") => "📖",
                        var n when n.Contains("cienc") => "🔬",
                        var n when n.Contains("art") => "🎨",
                        _ => "✨"
                    };
                    string mensaje = dias >= 14
                        ? $"{emoji} ¡Te extrañamos en {nombre}! No has practicado en {dias} días. ¡Vuelve y gana puntos extra! {marcador}"
                        : $"{emoji} ¡Tu progreso en {nombre} te espera! Llevas {dias} días sin practicar. {marcador}";

                    // Regalo simbólico: 10 SP al volver, para invitar
                    var ins = new SqlCommand(
                        "INSERT INTO NotificacionEstudiante (id_usuario, mensaje, puntos_regalo) VALUES (@id, @m, @p)", conn);
                    ins.Parameters.AddWithValue("@id", idUsuario);
                    ins.Parameters.AddWithValue("@m", mensaje);
                    ins.Parameters.AddWithValue("@p", 10);
                    await ins.ExecuteNonQueryAsync();
                    creadas++;

                    // Tope: no más de 2 recordatorios por sesión, no abrumar al niño.
                    if (creadas >= 2) break;
                }
                return creadas;
            }
            catch { return 0; }
        }

        public static async Task<List<NotificacionEstudiante>> ObtenerNotificacionesNoLeidasAsync(int idUsuario)
        {
            var lista = new List<NotificacionEstudiante>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = "SELECT id_notificacion, mensaje, puntos_regalo, fecha FROM NotificacionEstudiante WHERE id_usuario = @id AND leida = 0 ORDER BY fecha ASC";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new NotificacionEstudiante
                {
                    Id = r.GetInt32(0), IdUsuario = idUsuario,
                    Mensaje = r.GetString(1), PuntosRegalo = r.GetInt32(2),
                    Fecha = r.GetDateTime(3), Leida = false
                });
            }
            return lista;
        }

        public static async Task MarcarNotificacionLeidaAsync(int idNotificacion, int idUsuario, int puntosRegalo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = "UPDATE NotificacionEstudiante SET leida = 1 WHERE id_notificacion = @id";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idNotificacion);
            await cmd.ExecuteNonQueryAsync();

            if (puntosRegalo > 0)
            {
                var sqlPuntos = "UPDATE PerfilEstudiante SET star_points = star_points + @p, puntos_historicos = puntos_historicos + @p WHERE id_usuario = @id";
                await using var cmdPuntos = new SqlCommand(sqlPuntos, conn);
                cmdPuntos.Parameters.AddWithValue("@p", puntosRegalo);
                cmdPuntos.Parameters.AddWithValue("@id", idUsuario);
                await cmdPuntos.ExecuteNonQueryAsync();
            }
        }

        public static async Task<int> ContarActividadJugadaHoyAsync(int idUsuario, int idActividad)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT COUNT(*) FROM HistorialActividad 
                        WHERE id_usuario = @idUser AND id_actividad = @idAct 
                        AND CAST(fecha_realizada AS DATE) = CAST(GETDATE() AS DATE)";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@idUser", idUsuario);
            cmd.Parameters.AddWithValue("@idAct", idActividad);
            return (int)(await cmd.ExecuteScalarAsync() ?? 0);
        }

        public static async Task BackupDatabaseAsync(string backupFilePath)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var builder = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(AppConfig.ConnStr);
            string dbName = builder.InitialCatalog;
            if (string.IsNullOrWhiteSpace(dbName)) dbName = "LuminaKids";
            var cmd = new SqlCommand(
                $"BACKUP DATABASE [{dbName}] TO DISK = @path WITH COMPRESSION, STATS = 10", conn);
            cmd.Parameters.AddWithValue("@path", backupFilePath);
            cmd.CommandTimeout = 300;
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task EnviarNotificacionMasivaAsync(string mensaje, int puntosRegalo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"INSERT INTO NotificacionEstudiante (id_usuario, mensaje, puntos_regalo, leida, fecha)
                        SELECT id_usuario, @m, @p, 0, GETDATE() FROM Usuario WHERE rol = 'estudiante' AND activo = 1";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@m", mensaje);
            cmd.Parameters.AddWithValue("@p", puntosRegalo);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== MODO JEFE (EVENTOS GLOBALES) =====
        public static async Task CrearEventoGlobalAsync(string nombre, string tipo, DateTime inicio, DateTime fin, double multiplicador)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"INSERT INTO EventoGlobal (nombre, tipo, fecha_inicio, fecha_fin, multiplicador, activo)
                        VALUES (@n, @t, @fi, @ff, @m, 1)";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@n", nombre);
            cmd.Parameters.AddWithValue("@t", tipo);
            cmd.Parameters.AddWithValue("@fi", inicio);
            cmd.Parameters.AddWithValue("@ff", fin);
            cmd.Parameters.AddWithValue("@m", multiplicador);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task<double> GetMultiplicadorEventoActivoAsync()
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var sql = @"SELECT TOP 1 multiplicador FROM EventoGlobal 
                            WHERE activo = 1 AND fecha_inicio <= GETDATE() AND fecha_fin >= GETDATE()
                            ORDER BY id_evento DESC";
                await using var cmd = new SqlCommand(sql, conn);
                var result = await cmd.ExecuteScalarAsync();
                return result != null && result != DBNull.Value ? Convert.ToDouble(result) : 1.0;
            }
            catch { return 1.0; }
        }

        // ===== AGREGAR STARPOINTS (Ruleta, etc.) =====
        public static async Task AgregarStarPointsAsync(int idUsuario, int puntos)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = "UPDATE PerfilEstudiante SET star_points = star_points + @p, puntos_historicos = ISNULL(puntos_historicos,0) + @p WHERE id_usuario = @id";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@p", puntos);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await cmd.ExecuteNonQueryAsync();
        }

        public static async Task AplicarBonoPremiumAsync(int idUsuario, int bono)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = "UPDATE PerfilEstudiante SET star_points = star_points + @p, experiencia_xp = experiencia_xp + @p, puntos_historicos = ISNULL(puntos_historicos,0) + @p WHERE id_usuario = @id";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@p", bono);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await cmd.ExecuteNonQueryAsync();
        }

        // ===== GUARDAR NIVEL MASCOTA (Star Pass) =====
        public static async Task SaveNivelMascotaAsync(int idUsuario, int nivelMascota, string tipoMascota)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            // Make sure columns exist
            try
            {
                var sql = "UPDATE PerfilEstudiante SET nivel_mascota = @nivel, tipo_mascota = @tipo WHERE id_usuario = @id";
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@nivel", nivelMascota);
                cmd.Parameters.AddWithValue("@tipo", tipoMascota);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { /* Column may not exist yet */ }
        }

        // ===== EQUIPAR TÍTULO DIRECTAMENTE (usado por el Star Pass) =====
        // El Star Pass otorga títulos como recompensa sin pasar por la tienda.
        // Este método los aplica al perfil directamente.
        public static async Task SaveTituloActualAsync(int idUsuario, string titulo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            try
            {
                var cmd = new SqlCommand("UPDATE PerfilEstudiante SET titulo_actual = @t WHERE id_usuario = @id", conn);
                cmd.Parameters.AddWithValue("@t", (object?)titulo ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { /* silenciado: la columna puede no existir todavía */ }
        }

        // ===== EQUIPAR AVATAR DIRECTAMENTE (usado por el Star Pass) =====
        public static async Task SaveAvatarActualAsync(int idUsuario, string avatar)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            try
            {
                var cmd = new SqlCommand("UPDATE PerfilEstudiante SET avatar_actual = @a WHERE id_usuario = @id", conn);
                cmd.Parameters.AddWithValue("@a", (object?)avatar ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // ===== RULETA DIARIA - GATE EN BD =====
        // Antes el gate vivía en %APPDATA% como archivo de texto: cualquiera lo borraba
        // y abusaba la ruleta. Ahora se chequea en BD.
        public static async Task<bool> YaUsoRuletaHoyAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                // Asegurar que la columna existe
                var check = new SqlCommand("SELECT COL_LENGTH('PerfilEstudiante','ultima_ruleta_fecha')", conn);
                if (await check.ExecuteScalarAsync() is DBNull or null)
                {
                    await new SqlCommand("ALTER TABLE PerfilEstudiante ADD ultima_ruleta_fecha DATE NULL", conn).ExecuteNonQueryAsync();
                }
                var cmd = new SqlCommand("SELECT ultima_ruleta_fecha FROM PerfilEstudiante WHERE id_usuario = @id", conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                var val = await cmd.ExecuteScalarAsync();
                if (val == null || val == DBNull.Value) return false;
                return ((DateTime)val).Date == DateTime.Today;
            }
            catch { return false; }
        }

        public static async Task MarcarRuletaUsadaHoyAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                // Asegurar columna
                var check = new SqlCommand("SELECT COL_LENGTH('PerfilEstudiante','ultima_ruleta_fecha')", conn);
                if (await check.ExecuteScalarAsync() is DBNull or null)
                {
                    await new SqlCommand("ALTER TABLE PerfilEstudiante ADD ultima_ruleta_fecha DATE NULL", conn).ExecuteNonQueryAsync();
                }
                var cmd = new SqlCommand("UPDATE PerfilEstudiante SET ultima_ruleta_fecha = CAST(GETDATE() AS DATE) WHERE id_usuario = @id", conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // ============================================================
        //   DIFICULTAD ADAPTATIVA (Feature E)
        // ------------------------------------------------------------
        //   Cada estudiante tiene un nivel de habilidad por ÁREA que va
        //   de 0.5 (necesita refuerzo) a 2.0 (avanzado), arrancando en 1.0.
        //
        //   La habilidad se ajusta automáticamente al completar actividades:
        //     - 3 puntajes ≥85% seguidos en la misma área → +0.1
        //     - Puntaje individual ≥90% en nivel avanzado → +0.1 directo
        //     - 2 puntajes <50% seguidos → -0.1
        //
        //   La UI del estudiante usa esto para:
        //     - Si habilidad < 0.8: destacar actividades "fáciles" y mostrar
        //       mensaje de ánimo del mascota.
        //     - Si habilidad > 1.5: desbloquear actividades del siguiente nivel
        //       con un badge "Desafío Desbloqueado ⚡".
        //
        //   La tabla HabilidadEstudiante se auto-crea al primer uso (defensivo).
        // ============================================================

        private static async Task EnsureHabilidadTablaAsync(SqlConnection conn)
        {
            // Si la tabla no existe, la creamos. Idempotente.
            var check = new SqlCommand(@"SELECT OBJECT_ID('HabilidadEstudiante', 'U')", conn);
            if (await check.ExecuteScalarAsync() is DBNull or null)
            {
                var create = new SqlCommand(@"
                    CREATE TABLE HabilidadEstudiante (
                        id_habilidad INT IDENTITY(1,1) PRIMARY KEY,
                        id_usuario INT NOT NULL,
                        id_area INT NOT NULL,
                        valor FLOAT NOT NULL DEFAULT 1.0,
                        racha_buenas INT NOT NULL DEFAULT 0,
                        racha_malas INT NOT NULL DEFAULT 0,
                        ultima_actualizacion DATETIME NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT UQ_HabilidadEstudiante UNIQUE (id_usuario, id_area)
                    )", conn);
                await create.ExecuteNonQueryAsync();
            }
        }

        /// <summary>Obtiene el valor de habilidad del estudiante en un área. 1.0 si nunca tuvo registro.</summary>
        public static async Task<double> GetHabilidadAsync(int idUsuario, int idArea)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureHabilidadTablaAsync(conn);

                var cmd = new SqlCommand("SELECT valor FROM HabilidadEstudiante WHERE id_usuario = @u AND id_area = @a", conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@a", idArea);
                var val = await cmd.ExecuteScalarAsync();
                if (val == null || val == DBNull.Value) return 1.0;
                return Convert.ToDouble(val);
            }
            catch { return 1.0; }
        }

        /// <summary>Devuelve todas las habilidades del estudiante en un dict id_area -> valor.</summary>
        public static async Task<Dictionary<int, double>> GetHabilidadesAsync(int idUsuario)
        {
            var dict = new Dictionary<int, double>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureHabilidadTablaAsync(conn);

                var cmd = new SqlCommand("SELECT id_area, valor FROM HabilidadEstudiante WHERE id_usuario = @u", conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    dict[r.GetInt32(0)] = Convert.ToDouble(r.GetValue(1));
                }
            }
            catch { }
            return dict;
        }

        /// <summary>
        /// Ajusta la habilidad del estudiante tras completar una actividad.
        /// Devuelve el delta (-0.1, 0, o +0.1) para que la UI pueda mostrar feedback.
        /// </summary>
        public static async Task<double> AjustarHabilidadAsync(int idUsuario, int idArea, int puntaje, string nivelActividad)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureHabilidadTablaAsync(conn);

                // Leer (o crear) la fila actual
                var read = new SqlCommand(
                    "SELECT valor, racha_buenas, racha_malas FROM HabilidadEstudiante WHERE id_usuario = @u AND id_area = @a", conn);
                read.Parameters.AddWithValue("@u", idUsuario);
                read.Parameters.AddWithValue("@a", idArea);

                double valor = 1.0;
                int rachaBuenas = 0, rachaMalas = 0;
                bool existeFila = false;
                using (var r = await read.ExecuteReaderAsync())
                {
                    if (await r.ReadAsync())
                    {
                        existeFila = true;
                        valor = Convert.ToDouble(r.GetValue(0));
                        rachaBuenas = r.GetInt32(1);
                        rachaMalas = r.GetInt32(2);
                    }
                }

                // Aplicar reglas
                double delta = 0;
                if (puntaje >= 85)
                {
                    rachaBuenas++; rachaMalas = 0;
                    if (rachaBuenas >= 3)
                    {
                        delta = +0.1; rachaBuenas = 0;
                    }
                    // Atajo: bonus directo si fue avanzado con ≥90%
                    if (puntaje >= 90 && string.Equals(nivelActividad, "Avanzado", StringComparison.OrdinalIgnoreCase))
                    {
                        delta = Math.Max(delta, 0.1);
                    }
                }
                else if (puntaje < 50)
                {
                    rachaMalas++; rachaBuenas = 0;
                    if (rachaMalas >= 2)
                    {
                        delta = -0.1; rachaMalas = 0;
                    }
                }
                else
                {
                    // Puntaje medio: rompe ambas rachas pero no ajusta valor
                    rachaBuenas = 0; rachaMalas = 0;
                }

                double nuevoValor = Math.Max(0.5, Math.Min(2.0, valor + delta));

                // Persistir
                SqlCommand write;
                if (existeFila)
                {
                    write = new SqlCommand(@"UPDATE HabilidadEstudiante
                        SET valor = @v, racha_buenas = @rb, racha_malas = @rm, ultima_actualizacion = GETDATE()
                        WHERE id_usuario = @u AND id_area = @a", conn);
                }
                else
                {
                    write = new SqlCommand(@"INSERT INTO HabilidadEstudiante
                        (id_usuario, id_area, valor, racha_buenas, racha_malas)
                        VALUES (@u, @a, @v, @rb, @rm)", conn);
                }
                write.Parameters.AddWithValue("@u", idUsuario);
                write.Parameters.AddWithValue("@a", idArea);
                write.Parameters.AddWithValue("@v", nuevoValor);
                write.Parameters.AddWithValue("@rb", rachaBuenas);
                write.Parameters.AddWithValue("@rm", rachaMalas);
                await write.ExecuteNonQueryAsync();

                return delta;
            }
            catch { return 0; }
        }

        /// <summary>Nombre del área que tiene la habilidad MÁS BAJA del estudiante (para sugerencias).
        /// Devuelve null si no hay datos o todo está balanceado.</summary>
        public static async Task<(string area, double valor)?> GetAreaMasDebilAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureHabilidadTablaAsync(conn);

                var cmd = new SqlCommand(@"SELECT TOP 1 a.nombre, h.valor
                    FROM HabilidadEstudiante h JOIN AreaAprendizaje a ON a.id_area = h.id_area
                    WHERE h.id_usuario = @u AND h.valor < 0.95
                    ORDER BY h.valor ASC", conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    return (r.GetString(0), Convert.ToDouble(r.GetValue(1)));
                }
            }
            catch { }
            return null;
        }

        // ============================================================
        //   KNOWLEDGE TRACING (Feature E avanzado)
        // ------------------------------------------------------------
        //   Bayesian Knowledge Tracing simplificado por concepto.
        //   Cada actividad cubre uno o más conceptos. Después de cada
        //   intento del niño, actualizamos la probabilidad estimada de
        //   que domine ese concepto, usando los 4 parámetros clásicos:
        //
        //     pInit  = 0.20  probabilidad inicial de dominio
        //     pLearn = 0.18  prob. de aprender por intento
        //     pSlip  = 0.10  prob. de fallar pese a dominar
        //     pGuess = 0.20  prob. de acertar sin dominar
        //
        //   Las tres tablas (ConceptoEducativo, ActividadConcepto,
        //   MasteryConcepto) se auto-crean al primer uso. Si no hay
        //   conceptos sembrados todavía, GetRecomendacionesAsync
        //   degrada gracefully al sistema simple (habilidad por área).
        // ============================================================

        private const double BKT_INIT  = 0.20;
        private const double BKT_LEARN = 0.18;
        private const double BKT_SLIP  = 0.10;
        private const double BKT_GUESS = 0.20;

        private static async Task EnsureBktTablasAsync(SqlConnection conn)
        {
            // ConceptoEducativo: catálogo de conceptos (ej: "Suma básica")
            var c1 = new SqlCommand("SELECT OBJECT_ID('ConceptoEducativo','U')", conn);
            if (await c1.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE ConceptoEducativo (
                        id_concepto INT IDENTITY(1,1) PRIMARY KEY,
                        nombre NVARCHAR(120) NOT NULL,
                        id_area INT NOT NULL,
                        CONSTRAINT UQ_Concepto_AreaNombre UNIQUE (id_area, nombre)
                    )", conn).ExecuteNonQueryAsync();
            }
            // ActividadConcepto: relación M:N actividad↔concepto con peso
            var c2 = new SqlCommand("SELECT OBJECT_ID('ActividadConcepto','U')", conn);
            if (await c2.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE ActividadConcepto (
                        id_actividad INT NOT NULL,
                        id_concepto INT NOT NULL,
                        peso FLOAT NOT NULL DEFAULT 1.0,
                        PRIMARY KEY (id_actividad, id_concepto)
                    )", conn).ExecuteNonQueryAsync();
            }
            // MasteryConcepto: tracking del dominio del estudiante
            var c3 = new SqlCommand("SELECT OBJECT_ID('MasteryConcepto','U')", conn);
            if (await c3.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE MasteryConcepto (
                        id_usuario INT NOT NULL,
                        id_concepto INT NOT NULL,
                        p_mastery FLOAT NOT NULL DEFAULT 0.2,
                        intentos INT NOT NULL DEFAULT 0,
                        ultima_actualizacion DATETIME NOT NULL DEFAULT GETDATE(),
                        PRIMARY KEY (id_usuario, id_concepto)
                    )", conn).ExecuteNonQueryAsync();
            }
            // PreguntaEducativa: banco de preguntas
            var c4 = new SqlCommand("SELECT OBJECT_ID('PreguntaEducativa','U')", conn);
            if (await c4.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE PreguntaEducativa (
                        id_pregunta INT IDENTITY(1,1) PRIMARY KEY,
                        id_concepto INT NOT NULL,
                        texto NVARCHAR(500) NOT NULL,
                        opcion_correcta NVARCHAR(250) NOT NULL,
                        opcion_b NVARCHAR(250) NOT NULL,
                        opcion_c NVARCHAR(250) NOT NULL,
                        opcion_d NVARCHAR(250) NOT NULL,
                        explicacion NVARCHAR(1000) NULL,
                        nivel INT NOT NULL DEFAULT 1,
                        activo BIT NOT NULL DEFAULT 1,
                        CONSTRAINT FK_Pregunta_Concepto FOREIGN KEY (id_concepto) REFERENCES ConceptoEducativo(id_concepto)
                    )", conn).ExecuteNonQueryAsync();
            }
            // PreguntaVista: control de anti-repetición de 24 horas
            var c5 = new SqlCommand("SELECT OBJECT_ID('PreguntaVista','U')", conn);
            if (await c5.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE PreguntaVista (
                        id_usuario INT NOT NULL,
                        id_pregunta INT NOT NULL,
                        fecha_vista DATETIME NOT NULL DEFAULT GETDATE(),
                        PRIMARY KEY (id_usuario, id_pregunta),
                        CONSTRAINT FK_PreguntaVista_Usuario FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario) ON DELETE CASCADE,
                        CONSTRAINT FK_PreguntaVista_Pregunta FOREIGN KEY (id_pregunta) REFERENCES PreguntaEducativa(id_pregunta) ON DELETE CASCADE
                    )", conn).ExecuteNonQueryAsync();
            }
            // DiagnosticoInicial: control de diagnóstico inicial
            var c6 = new SqlCommand("SELECT OBJECT_ID('DiagnosticoInicial','U')", conn);
            if (await c6.ExecuteScalarAsync() is DBNull or null)
            {
                await new SqlCommand(@"
                    CREATE TABLE DiagnosticoInicial (
                        id_usuario INT PRIMARY KEY,
                        completado BIT NOT NULL DEFAULT 1,
                        fecha_completado DATETIME NOT NULL DEFAULT GETDATE(),
                        CONSTRAINT FK_Diagnostico_Usuario FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario) ON DELETE CASCADE
                    )", conn).ExecuteNonQueryAsync();
            }
        }

        /// <summary>
        /// Inicializa el catálogo de conceptos básicos y los liga a actividades
        /// existentes por heurística (matching de palabras clave en nombre/área).
        /// Idempotente: solo crea lo que falte.
        /// </summary>
        public static async Task SeedConceptosSiHaceFaltaAsync()
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);

                // ¿Ya hay conceptos? Si no, los sembramos.
                var chk = new SqlCommand("SELECT COUNT(*) FROM ConceptoEducativo", conn);
                int n = (int)(await chk.ExecuteScalarAsync() ?? 0);
                if (n == 0)
                {
                    // Mapa: nombre_area_likeness → lista de conceptos
                    // (Las áreas reales del catálogo son: Matemáticas, Lengua/Lectura,
                    //  Ciencias, Arte, etc. Buscamos por LIKE.)
                    var conceptosPorArea = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["Matem"] = new[] {
                            "Conteo y números", "Suma básica", "Suma con llevadas",
                            "Resta básica", "Resta con préstamo", "Comparación de números",
                            "Multiplicación inicial", "Patrones y secuencias", "Resolución de problemas", "División básica"
                        },
                        ["Lectur"] = new[] {
                            "Reconocimiento de letras", "Sonidos y fonemas", "Sílabas",
                            "Palabras frecuentes", "Comprensión literal", "Comprensión inferencial",
                            "Vocabulario", "Fluidez lectora", "Gramática"
                        },
                        ["Lengua"] = new[] {
                            "Reconocimiento de letras", "Sonidos y fonemas", "Sílabas",
                            "Palabras frecuentes", "Comprensión literal", "Vocabulario", "Gramática"
                        },
                        ["Cienc"] = new[] {
                            "Seres vivos", "Cuerpo humano", "Estados de la materia",
                            "Clima y tiempo", "El sistema solar", "Animales y hábitats"
                        },
                        ["Art"] = new[] {
                            "Colores primarios", "Formas geométricas", "Creatividad",
                            "Reconocimiento de patrones visuales"
                        },
                        ["Emoc"] = new[] {
                            "Identificación de emociones", "Empatía", "Autorregulación",
                            "Habilidades sociales"
                        },
                        ["Motor"] = new[] {
                            "Coordinación ojo-mano", "Trazado", "Motricidad fina"
                        },
                    };

                    // Insertar conceptos atados a cada area existente
                    var cmdAreas = new SqlCommand("SELECT id_area, nombre FROM AreaAprendizaje", conn);
                    var areas = new List<(int id, string nombre)>();
                    using (var r = await cmdAreas.ExecuteReaderAsync())
                    {
                        while (await r.ReadAsync())
                            areas.Add((r.GetInt32(0), r.GetString(1)));
                    }
                    foreach (var (idA, nomA) in areas)
                    {
                        // Buscar el primer key que matchee como substring del nombre del área
                        foreach (var kv in conceptosPorArea)
                        {
                            if (nomA.IndexOf(kv.Key, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                foreach (var conceptoNombre in kv.Value)
                                {
                                    var ins = new SqlCommand(@"
                                        IF NOT EXISTS (SELECT 1 FROM ConceptoEducativo WHERE id_area = @a AND nombre = @n)
                                            INSERT INTO ConceptoEducativo (nombre, id_area) VALUES (@n, @a)", conn);
                                    ins.Parameters.AddWithValue("@n", conceptoNombre);
                                    ins.Parameters.AddWithValue("@a", idA);
                                    await ins.ExecuteNonQueryAsync();
                                }
                                break; // un área matchea con un solo keyword
                            }
                        }
                    }

                    // Asignar conceptos a actividades por matching heurístico de palabras
                    // (cada actividad obtiene 1-3 conceptos relevantes de su área)
                    var actsCmd = new SqlCommand(@"
                        SELECT a.id_actividad, a.nombre, a.id_area
                        FROM Actividad a WHERE a.activo = 1", conn);
                    var acts = new List<(int id, string nombre, int idArea)>();
                    using (var r = await actsCmd.ExecuteReaderAsync())
                    {
                        while (await r.ReadAsync())
                            acts.Add((r.GetInt32(0), r.GetString(1), r.GetInt32(2)));
                    }
                    foreach (var (idAct, nomAct, idAreaAct) in acts)
                    {
                        // Traer todos los conceptos del área de esa actividad
                        var concCmd = new SqlCommand("SELECT id_concepto, nombre FROM ConceptoEducativo WHERE id_area = @a", conn);
                        concCmd.Parameters.AddWithValue("@a", idAreaAct);
                        var conceptosDelArea = new List<(int id, string nombre)>();
                        using (var r2 = await concCmd.ExecuteReaderAsync())
                        {
                            while (await r2.ReadAsync())
                                conceptosDelArea.Add((r2.GetInt32(0), r2.GetString(1)));
                        }
                        if (conceptosDelArea.Count == 0) continue;

                        // Matching: si el nombre de la actividad contiene una palabra del concepto, lo ligamos.
                        // Si no matchea ninguno, ligamos el primero del área como fallback.
                        var matches = new List<int>();
                        foreach (var (idC, nomC) in conceptosDelArea)
                        {
                            // Comparamos primera palabra del concepto en el nombre de la actividad
                            string firstWord = nomC.Split(' ')[0];
                            if (nomAct.IndexOf(firstWord, StringComparison.OrdinalIgnoreCase) >= 0)
                                matches.Add(idC);
                        }
                        if (matches.Count == 0) matches.Add(conceptosDelArea[0].id);

                        // Tope: no más de 3 conceptos por actividad
                        foreach (var idC in matches.Take(3))
                        {
                            var ins = new SqlCommand(@"
                                IF NOT EXISTS (SELECT 1 FROM ActividadConcepto WHERE id_actividad = @ia AND id_concepto = @ic)
                                    INSERT INTO ActividadConcepto (id_actividad, id_concepto, peso) VALUES (@ia, @ic, 1.0)", conn);
                            ins.Parameters.AddWithValue("@ia", idAct);
                            ins.Parameters.AddWithValue("@ic", idC);
                            await ins.ExecuteNonQueryAsync();
                        }
                    }
                }

                // Siempre intentamos sembrar las preguntas educativas en la base de datos
                await SeedPreguntasEducativasAsync(conn);
            }
            catch { /* el seed es best-effort; si falla, el sistema usa el adaptativo simple */ }
        }

        /// <summary>
        /// Aplica la regla de Bayesian Knowledge Tracing tras un intento.
        /// Llamado automáticamente desde AjustarHabilidadAsync.
        /// 'correcto' es true si puntaje >= 70%, false si no.
        /// </summary>
        public static async Task ActualizarMasteryConceptosAsync(int idUsuario, int idActividad, bool correcto)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);

                // ¿Esta actividad tiene conceptos? Si no, salir.
                var conceptos = new List<(int idConcepto, double peso)>();
                var qConc = new SqlCommand(@"SELECT id_concepto, peso FROM ActividadConcepto
                    WHERE id_actividad = @ia", conn);
                qConc.Parameters.AddWithValue("@ia", idActividad);
                using (var r = await qConc.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                        conceptos.Add((r.GetInt32(0), Convert.ToDouble(r.GetValue(1))));
                }
                if (conceptos.Count == 0) return;

                foreach (var (idC, peso) in conceptos)
                {
                    // Leer mastery actual (insert if missing)
                    var read = new SqlCommand(@"SELECT p_mastery, intentos FROM MasteryConcepto
                        WHERE id_usuario = @u AND id_concepto = @c", conn);
                    read.Parameters.AddWithValue("@u", idUsuario);
                    read.Parameters.AddWithValue("@c", idC);

                    double pMastery = BKT_INIT;
                    int intentos = 0;
                    bool existe = false;
                    using (var r = await read.ExecuteReaderAsync())
                    {
                        if (await r.ReadAsync())
                        {
                            existe = true;
                            pMastery = Convert.ToDouble(r.GetValue(0));
                            intentos = r.GetInt32(1);
                        }
                    }

                    // ===== BKT update step =====
                    // P(mastery | obs) =  (P(obs | mastery) * P(mastery)) / P(obs)
                    double pObsGivenMastery = correcto ? (1 - BKT_SLIP) : BKT_SLIP;
                    double pObsGivenNot    = correcto ? BKT_GUESS       : (1 - BKT_GUESS);
                    double pObs = pObsGivenMastery * pMastery + pObsGivenNot * (1 - pMastery);
                    double pPosterior = pObs > 0 ? (pObsGivenMastery * pMastery) / pObs : pMastery;

                    // Step de aprendizaje: incluso si no dominaba, puede haber aprendido
                    double pAfter = pPosterior + (1 - pPosterior) * BKT_LEARN;
                    // Aplicar peso: si la actividad tocaba ligeramente este concepto,
                    // el ajuste es menor (interpolamos entre el viejo y el nuevo).
                    double pesoClamp = Math.Max(0.0, Math.Min(1.0, peso));
                    double pNuevo = pMastery + (pAfter - pMastery) * pesoClamp;
                    pNuevo = Math.Max(0.01, Math.Min(0.99, pNuevo));

                    intentos++;

                    SqlCommand write;
                    if (existe)
                    {
                        write = new SqlCommand(@"UPDATE MasteryConcepto
                            SET p_mastery = @p, intentos = @n, ultima_actualizacion = GETDATE()
                            WHERE id_usuario = @u AND id_concepto = @c", conn);
                    }
                    else
                    {
                        write = new SqlCommand(@"INSERT INTO MasteryConcepto
                            (id_usuario, id_concepto, p_mastery, intentos) VALUES (@u, @c, @p, @n)", conn);
                    }
                    write.Parameters.AddWithValue("@u", idUsuario);
                    write.Parameters.AddWithValue("@c", idC);
                    write.Parameters.AddWithValue("@p", pNuevo);
                    write.Parameters.AddWithValue("@n", intentos);
                    await write.ExecuteNonQueryAsync();
                }
            }
            catch { }
        }

        /// <summary>
        /// Recomienda actividades para el estudiante priorizando conceptos
        /// con menor mastery. Devuelve hasta 'tope' actividades (default 5).
        /// Si BKT no está sembrado, devuelve lista vacía y deja al caller usar
        /// el sistema simple.
        /// </summary>
        public static async Task<List<int>> GetActividadesRecomendadasBktAsync(int idUsuario, int tope = 5)
        {
            var resultado = new List<int>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);

                // Top conceptos con menor mastery (y al menos 1 intento existente, para
                // evitar sugerir conceptos completamente nuevos antes de los probados)
                var sql = @"
                    SELECT TOP 8 c.id_concepto, ISNULL(m.p_mastery, @init) AS p
                    FROM ConceptoEducativo c
                    LEFT JOIN MasteryConcepto m ON m.id_concepto = c.id_concepto AND m.id_usuario = @u
                    WHERE c.id_area IN (SELECT id_area FROM MateriaEstudiante WHERE id_usuario = @u)
                    ORDER BY p ASC";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@init", BKT_INIT);
                var conceptosDebiles = new List<int>();
                using (var r = await cmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                        conceptosDebiles.Add(r.GetInt32(0));
                }
                if (conceptosDebiles.Count == 0) return resultado;

                // Actividades activas que cubren esos conceptos, sin haber sido completadas hoy
                string inList = string.Join(",", conceptosDebiles);
                var actSql = $@"
                    SELECT TOP (@tope) DISTINCT a.id_actividad
                    FROM Actividad a
                    JOIN ActividadConcepto ac ON ac.id_actividad = a.id_actividad
                    WHERE a.activo = 1
                      AND ac.id_concepto IN ({inList})
                      AND a.id_area IN (SELECT id_area FROM MateriaEstudiante WHERE id_usuario = @u)
                      AND NOT EXISTS (
                          SELECT 1 FROM HistorialActividad h
                          WHERE h.id_usuario = @u AND h.id_actividad = a.id_actividad
                            AND CAST(h.fecha_realizada AS DATE) = CAST(GETDATE() AS DATE)
                            AND h.completada = 1
                      )";
                var acmd = new SqlCommand(actSql, conn);
                acmd.Parameters.AddWithValue("@u", idUsuario);
                acmd.Parameters.AddWithValue("@tope", tope);
                using (var r = await acmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                        resultado.Add(r.GetInt32(0));
                }
            }
            catch { }
            return resultado;
        }

        /// <summary>Devuelve un resumen de los conceptos más débiles para el dashboard.</summary>
        public static async Task<List<(string concepto, string area, double mastery)>> GetTopConceptosDebilesAsync(int idUsuario, int tope = 5)
        {
            var lista = new List<(string, string, double)>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);

                var sql = @"
                    SELECT TOP (@tope) c.nombre, a.nombre, m.p_mastery
                    FROM MasteryConcepto m
                    JOIN ConceptoEducativo c ON c.id_concepto = m.id_concepto
                    JOIN AreaAprendizaje a ON a.id_area = c.id_area
                    WHERE m.id_usuario = @u AND m.p_mastery < 0.6
                    ORDER BY m.p_mastery ASC";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@tope", tope);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    lista.Add((r.GetString(0), r.GetString(1), Convert.ToDouble(r.GetValue(2))));
            }
            catch { }
            return lista;
        }

        /// <summary>Top conceptos dominados (p_mastery >= 0.7) ordenados por mastery desc.</summary>
        public static async Task<List<(string concepto, string area, double mastery)>> GetTopConceptosDominadosAsync(int idUsuario, int tope = 5)
        {
            var lista = new List<(string, string, double)>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);

                var sql = @"
                    SELECT TOP (@tope) c.nombre, a.nombre, m.p_mastery
                    FROM MasteryConcepto m
                    JOIN ConceptoEducativo c ON c.id_concepto = m.id_concepto
                    JOIN AreaAprendizaje a ON a.id_area = c.id_area
                    WHERE m.id_usuario = @u AND m.p_mastery >= 0.7
                    ORDER BY m.p_mastery DESC";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@tope", tope);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    lista.Add((r.GetString(0), r.GetString(1), Convert.ToDouble(r.GetValue(2))));
            }
            catch { }
            return lista;
        }

        /// <summary>Devuelve un diccionario id_area → nombre_area. Útil para joins en memoria.</summary>
        public static async Task<Dictionary<int, string>> GetAreasMapAsync()
        {
            var map = new Dictionary<int, string>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var cmd = new SqlCommand("SELECT id_area, nombre FROM AreaAprendizaje", conn);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    map[r.GetInt32(0)] = r.GetString(1);
            }
            catch { }
            return map;
        }

        /// <summary>Devuelve un diccionario id_concepto → nombre_concepto. Útil para joins en memoria.</summary>
        public static async Task<Dictionary<int, string>> GetConceptosMapAsync()
        {
            var map = new Dictionary<int, string>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var cmd = new SqlCommand("SELECT id_concepto, nombre FROM ConceptoEducativo", conn);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    map[r.GetInt32(0)] = r.GetString(1);
            }
            catch { }
            return map;
        }

        // ============================================================
        //   CRUD DE ACTIVIDADES (panel admin)
        // ------------------------------------------------------------
        //   Antes para crear actividades había que hacer INSERTs a mano
        //   en SSMS. Ahora hay un panel administrativo completo.
        // ============================================================

        public static async Task<List<TipoActividadVM>> GetTiposActividadAsync()
        {
            var lista = new List<TipoActividadVM>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("SELECT id_tipo, nombre FROM TipoActividad ORDER BY nombre", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lista.Add(new TipoActividadVM { Id = r.GetInt32(0), Nombre = r.GetString(1) });
            return lista;
        }

        public static async Task<List<AreaVM>> GetAreasParaCatalogoAsync()
        {
            var lista = new List<AreaVM>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("SELECT id_area, nombre FROM AreaAprendizaje ORDER BY nombre", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lista.Add(new AreaVM { Id = r.GetInt32(0), Nombre = r.GetString(1) });
            return lista;
        }

        public static async Task<List<NivelVM>> GetNivelesDificultadAsync()
        {
            var lista = new List<NivelVM>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("SELECT id_nivel, nombre FROM NivelDificultad ORDER BY orden", conn);
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
                lista.Add(new NivelVM { Id = r.GetInt32(0), Nombre = r.GetString(1) });
            return lista;
        }

        /// <summary>Devuelve la fila completa de una actividad (para edición).</summary>
        public static async Task<ActividadDetalle?> GetActividadDetalleAsync(int id)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand(@"SELECT id_actividad, id_tipo, id_area, id_nivel,
                                       nombre, descripcion, icono, puntos_base, xp_base, tiempo_seg, activo
                                       FROM Actividad WHERE id_actividad = @id", conn);
            cmd.Parameters.AddWithValue("@id", id);
            using var r = await cmd.ExecuteReaderAsync();
            if (!await r.ReadAsync()) return null;
            return new ActividadDetalle
            {
                Id = r.GetInt32(0), IdTipo = r.GetInt32(1), IdArea = r.GetInt32(2), IdNivel = r.GetInt32(3),
                Nombre = r.GetString(4),
                Descripcion = r.IsDBNull(5) ? null : r.GetString(5),
                Icono = SafeIcon(r.IsDBNull(6) ? null : r.GetString(6)),
                PuntosBase = r.GetInt32(7), XpBase = r.GetInt32(8),
                TiempoSegundos = r.IsDBNull(9) ? null : r.GetInt32(9),
                Activo = !r.IsDBNull(10) && Convert.ToBoolean(r.GetValue(10))
            };
        }

        /// <summary>Crea o actualiza una actividad. Devuelve el id de la fila afectada.</summary>
        public static async Task<int> UpsertActividadAsync(int? id, string nombre, string? descripcion,
            string? icono, int idTipo, int idArea, int idNivel,
            int puntos, int xp, int? tiempoSeg, bool activo)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            SqlCommand cmd;
            if (id.HasValue)
            {
                cmd = new SqlCommand(@"
                    UPDATE Actividad SET
                        nombre = @nombre, descripcion = @desc, icono = @icono,
                        id_tipo = @tipo, id_area = @area, id_nivel = @nivel,
                        puntos_base = @pts, xp_base = @xp, tiempo_seg = @t, activo = @ok
                    WHERE id_actividad = @id;
                    SELECT @id;", conn);
                cmd.Parameters.AddWithValue("@id", id.Value);
            }
            else
            {
                cmd = new SqlCommand(@"
                    INSERT INTO Actividad (id_tipo, id_area, id_nivel, nombre, descripcion, icono,
                                          puntos_base, xp_base, tiempo_seg, activo)
                    VALUES (@tipo, @area, @nivel, @nombre, @desc, @icono, @pts, @xp, @t, @ok);
                    SELECT CAST(SCOPE_IDENTITY() AS INT);", conn);
            }
            cmd.Parameters.AddWithValue("@nombre", nombre);
            cmd.Parameters.AddWithValue("@desc", (object?)descripcion ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@icono", (object?)icono ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@tipo", idTipo);
            cmd.Parameters.AddWithValue("@area", idArea);
            cmd.Parameters.AddWithValue("@nivel", idNivel);
            cmd.Parameters.AddWithValue("@pts", puntos);
            cmd.Parameters.AddWithValue("@xp", xp);
            cmd.Parameters.AddWithValue("@t", (object?)tiempoSeg ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@ok", activo);

            var res = await cmd.ExecuteScalarAsync();
            return res != null ? Convert.ToInt32(res) : 0;
        }

        /// <summary>Toggle activo/inactivo (no borra, preserva historial).</summary>
        public static async Task ToggleActividadActivaAsync(int idActividad, bool activa)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var cmd = new SqlCommand("UPDATE Actividad SET activo = @ok WHERE id_actividad = @id", conn);
            cmd.Parameters.AddWithValue("@ok", activa);
            cmd.Parameters.AddWithValue("@id", idActividad);
            await cmd.ExecuteNonQueryAsync();
        }

        /// <summary>Lista de actividades para el panel admin (incluye inactivas).</summary>
        public static async Task<List<ActividadDetalle>> GetActividadesAdminAsync(string? filtro = null)
        {
            var lista = new List<ActividadDetalle>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT id_actividad, id_tipo, id_area, id_nivel,
                              nombre, descripcion, icono, puntos_base, xp_base, tiempo_seg, activo
                       FROM Actividad";
            if (!string.IsNullOrEmpty(filtro))
                sql += " WHERE nombre LIKE @f OR descripcion LIKE @f";
            sql += " ORDER BY activo DESC, id_area, nombre";

            var cmd = new SqlCommand(sql, conn);
            if (!string.IsNullOrEmpty(filtro))
                cmd.Parameters.AddWithValue("@f", "%" + filtro + "%");
            using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                lista.Add(new ActividadDetalle
                {
                    Id = r.GetInt32(0), IdTipo = r.GetInt32(1), IdArea = r.GetInt32(2), IdNivel = r.GetInt32(3),
                    Nombre = r.GetString(4),
                    Descripcion = r.IsDBNull(5) ? null : r.GetString(5),
                    Icono = SafeIcon(r.IsDBNull(6) ? null : r.GetString(6)),
                    PuntosBase = r.GetInt32(7), XpBase = r.GetInt32(8),
                    TiempoSegundos = r.IsDBNull(9) ? null : r.GetInt32(9),
                    Activo = !r.IsDBNull(10) && Convert.ToBoolean(r.GetValue(10))
                });
            }
            return lista;
        }

        // ===== ANTI-DUPLICADO PARA SOLICITUDES DE PLAN =====
        // Evita que el estudiante mande la misma solicitud 50 veces y rompa la campana del admin.
        public static async Task<bool> YaExisteSolicitudPlanRecienteAsync(int idEstudiante, string planSolicitado)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                // Buscamos observaciones de tipo "Solicitud de Plan" del último día que mencionen ese plan
                var sql = @"SELECT COUNT(*) FROM Observacion
                            WHERE id_estudiante = @id
                              AND categoria = 'Solicitud de Plan'
                              AND fecha > DATEADD(HOUR, -24, GETDATE())
                              AND descripcion LIKE '%' + @plan + '%'";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", idEstudiante);
                cmd.Parameters.AddWithValue("@plan", planSolicitado);
                var n = (int)(await cmd.ExecuteScalarAsync() ?? 0);
                return n > 0;
            }
            catch { return false; /* en caso de error, permitir — mejor falso negativo que bloquear */ }
        }

        // ===== EQUIPAR TEMA DIRECTAMENTE (usado por el Star Pass) =====
        public static async Task SaveTemaColorAsync(int idUsuario, string tema)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            try
            {
                var cmd = new SqlCommand("UPDATE PerfilEstudiante SET tema_color = @t WHERE id_usuario = @id", conn);
                cmd.Parameters.AddWithValue("@t", (object?)tema ?? DBNull.Value);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // ===== GUARDAR PROGRESO STAR PASS (niveles reclamados) =====
        public static async Task SaveStarPassNivelReclamadoAsync(int idUsuario, int nivelReclamado)
        {
            await using var conn = GetConnection();
            await conn.OpenAsync();
            try
            {
                // Ensure column exists
                var checkCmd = new SqlCommand("SELECT COL_LENGTH('PerfilEstudiante','starpass_nivel_reclamado')", conn);
                var result = await checkCmd.ExecuteScalarAsync();
                if (result == null || result == DBNull.Value)
                {
                    await new SqlCommand("ALTER TABLE PerfilEstudiante ADD starpass_nivel_reclamado INT DEFAULT 0", conn).ExecuteNonQueryAsync();
                }
                var sql = "UPDATE PerfilEstudiante SET starpass_nivel_reclamado = @nivel WHERE id_usuario = @id";
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@nivel", nivelReclamado);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        public static async Task<int> GetStarPassNivelReclamadoAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var checkCmd = new SqlCommand("SELECT COL_LENGTH('PerfilEstudiante','starpass_nivel_reclamado')", conn);
                var result = await checkCmd.ExecuteScalarAsync();
                if (result == null || result == DBNull.Value) return 0;
                var sql = "SELECT ISNULL(starpass_nivel_reclamado, 0) FROM PerfilEstudiante WHERE id_usuario = @id";
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                var val = await cmd.ExecuteScalarAsync();
                return val != null && val != DBNull.Value ? (int)val : 0;
            }
            catch { return 0; }
        }

        // ===== FIX RACHA — proper logic =====
        public static async Task FixRachaAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                // Fix the racha using correct logic: read ultima_actividad BEFORE updating it
                var sql = @"
                    DECLARE @ultima DATETIME, @racha INT;
                    SELECT @ultima = ultima_actividad, @racha = racha_dias
                    FROM PerfilEstudiante WHERE id_usuario = @id;
                    
                    -- If last activity was yesterday, increment streak
                    IF @ultima IS NOT NULL AND CAST(@ultima AS DATE) = CAST(DATEADD(day,-1,GETDATE()) AS DATE)
                        SET @racha = @racha + 1;
                    -- If last activity was today, keep streak  
                    ELSE IF @ultima IS NOT NULL AND CAST(@ultima AS DATE) = CAST(GETDATE() AS DATE)
                        SET @racha = @racha; -- no change
                    -- If last activity was more than 1 day ago or null, reset
                    ELSE
                        SET @racha = 1;
                    
                    UPDATE PerfilEstudiante SET racha_dias = @racha, ultima_actividad = GETDATE() WHERE id_usuario = @id;";
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@id", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // ===== ACTIVIDADES COMPLETADAS POR AREA (para Mis Materias) =====
        public static async Task<List<(string Area, string Icono, int Completadas, int Total, int Xp)>> GetProgresoMateriasAsync(int idUsuario)
        {
            var list = new List<(string, string, int, int, int)>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT ar.nombre, ar.icono,
                (SELECT COUNT(DISTINCT ha.id_actividad) FROM HistorialActividad ha 
                 JOIN Actividad act ON act.id_actividad = ha.id_actividad 
                 WHERE ha.id_usuario = @id AND act.id_area = ar.id_area AND ha.completada = 1),
                (SELECT COUNT(*) FROM Actividad act WHERE act.id_area = ar.id_area AND act.activo = 1),
                ISNULL((SELECT experiencia FROM XpPorArea WHERE id_usuario = @id AND id_area = ar.id_area), 0)
                FROM AreaAprendizaje ar
                WHERE ar.id_area IN (SELECT id_area FROM MateriaEstudiante WHERE id_usuario = @id)
                   OR NOT EXISTS (SELECT 1 FROM MateriaEstudiante WHERE id_usuario = @id)
                ORDER BY ar.nombre";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add((r.GetString(0), r.IsDBNull(1) ? "" : r.GetString(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4)));
            }
            return list;
        }

        public static async Task<List<(string Area, string Icono, int JuegosCompletados, int JuegosTotal, int TareasCompletados, int TareasTotal, int Xp)>> GetProgresoMateriasDetalladoAsync(int idUsuario)
        {
            var list = new List<(string, string, int, int, int, int, int)>();
            await using var conn = GetConnection();
            await conn.OpenAsync();
            var sql = @"SELECT ar.nombre, ar.icono,
                -- Juegos completados
                (SELECT COUNT(DISTINCT ha.id_actividad) FROM HistorialActividad ha 
                 JOIN Actividad act ON act.id_actividad = ha.id_actividad 
                 JOIN TipoActividad ta ON ta.id_tipo = act.id_tipo
                 WHERE ha.id_usuario = @id AND act.id_area = ar.id_area AND ha.completada = 1 
                   AND ta.nombre IN ('Rompecabezas', 'Memoria', 'Motricidad', 'Juego de Rol')),
                -- Juegos total
                (SELECT COUNT(*) FROM Actividad act 
                 JOIN TipoActividad ta ON ta.id_tipo = act.id_tipo
                 WHERE act.id_area = ar.id_area AND act.activo = 1 
                   AND ta.nombre IN ('Rompecabezas', 'Memoria', 'Motricidad', 'Juego de Rol')),
                -- Tareas completadas
                (SELECT COUNT(DISTINCT ha.id_actividad) FROM HistorialActividad ha 
                 JOIN Actividad act ON act.id_actividad = ha.id_actividad 
                 JOIN TipoActividad ta ON ta.id_tipo = act.id_tipo
                 WHERE ha.id_usuario = @id AND act.id_area = ar.id_area AND ha.completada = 1 
                   AND ta.nombre NOT IN ('Rompecabezas', 'Memoria', 'Motricidad', 'Juego de Rol')),
                -- Tareas total
                (SELECT COUNT(*) FROM Actividad act 
                 JOIN TipoActividad ta ON ta.id_tipo = act.id_tipo
                 WHERE act.id_area = ar.id_area AND act.activo = 1 
                   AND ta.nombre NOT IN ('Rompecabezas', 'Memoria', 'Motricidad', 'Juego de Rol')),
                -- XP
                ISNULL((SELECT experiencia FROM XpPorArea WHERE id_usuario = @id AND id_area = ar.id_area), 0)
                FROM AreaAprendizaje ar
                WHERE ar.id_area IN (SELECT id_area FROM MateriaEstudiante WHERE id_usuario = @id)
                   OR NOT EXISTS (SELECT 1 FROM MateriaEstudiante WHERE id_usuario = @id)
                ORDER BY ar.nombre";
            await using var cmd = new SqlCommand(sql, conn);
            cmd.Parameters.AddWithValue("@id", idUsuario);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                list.Add((
                    r.GetString(0),
                    r.IsDBNull(1) ? "" : r.GetString(1),
                    r.GetInt32(2),
                    r.GetInt32(3),
                    r.GetInt32(4),
                    r.GetInt32(5),
                    r.GetInt32(6)
                ));
            }
            return list;
        }

        // ===== ENCONTRAR ACTIVIDAD MAS DEBIL POR AREA (BKT adaptativo para botón de Reforzar) =====
        public static async Task<Actividad?> GetActividadDebilPorAreaAsync(int idUsuario, string nombreArea)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                
                // Intentar buscar la actividad activa en el área solicitada con el menor mastery BKT.
                // Ordenamos por mastery ascendente. Las que no tienen registro (MasteryConcepto es null)
                // se ordenan primero con un valor por defecto (0.25) para que el alumno las intente.
                var sql = @"
                    SELECT TOP 1 a.id_actividad, a.nombre, a.descripcion, ta.nombre AS tipo, nd.nombre AS nivel, a.puntos_base, a.tiempo_seg, a.id_area, a.activo
                    FROM Actividad a
                    JOIN TipoActividad ta ON ta.id_tipo = a.id_tipo
                    JOIN NivelDificultad nd ON nd.id_nivel = a.id_nivel
                    JOIN ActividadConcepto ac ON ac.id_actividad = a.id_actividad
                    JOIN ConceptoEducativo c ON c.id_concepto = ac.id_concepto
                    JOIN AreaAprendizaje ar ON ar.id_area = c.id_area
                    LEFT JOIN MasteryConcepto m ON m.id_concepto = c.id_concepto AND m.id_usuario = @u
                    WHERE a.activo = 1 AND ar.nombre = @area
                    ORDER BY ISNULL(m.p_mastery, 0.25) ASC, a.nombre ASC";
                
                await using var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@area", nombreArea);
                
                await using var r = await cmd.ExecuteReaderAsync();
                if (await r.ReadAsync())
                {
                    return new Actividad
                    {
                        Id = r.GetInt32(0),
                        Nombre = r.GetString(1),
                        Descripcion = r.IsDBNull(2) ? "" : r.GetString(2),
                        Tipo = r.IsDBNull(3) ? "" : r.GetString(3),
                        Nivel = r.IsDBNull(4) ? "" : r.GetString(4),
                        PuntosBase = r.GetInt32(5),
                        TiempoSegundos = r.IsDBNull(6) ? 60 : r.GetInt32(6),
                        Area = nombreArea
                    };
                }
            }
            catch { }
            return null;
        }

        // ============================================================
        //   REPORTES VISUALES (panel admin)
        // ============================================================

        /// <summary>Cantidad de actividades completadas por día en los últimos 30 días.
        /// Devuelve lista ordenada de menor a mayor fecha (30 entradas, rellenando días sin actividad con 0).</summary>
        public static async Task<List<(DateTime fecha, int conteo)>> GetCurvaActividad30DiasAsync()
        {
            var resultado = new List<(DateTime, int)>();
            var datos = new Dictionary<DateTime, int>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var sql = @"SELECT CAST(fecha_realizada AS DATE) AS dia, COUNT(*) AS cnt
                            FROM HistorialActividad
                            WHERE completada = 1 AND fecha_realizada >= DATEADD(DAY, -29, CAST(GETDATE() AS DATE))
                            GROUP BY CAST(fecha_realizada AS DATE)
                            ORDER BY dia";
                var cmd = new SqlCommand(sql, conn);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    datos[r.GetDateTime(0).Date] = r.GetInt32(1);
            }
            catch { }

            // Rellenar los 30 días (faltantes con 0)
            DateTime inicio = DateTime.Today.AddDays(-29);
            for (int i = 0; i < 30; i++)
            {
                DateTime d = inicio.AddDays(i);
                resultado.Add((d, datos.TryGetValue(d, out int n) ? n : 0));
            }
            return resultado;
        }

        /// <summary>Distribución de planes: nombre + count de estudiantes.</summary>
        public static async Task<List<(string plan, int conteo)>> GetDistribucionPlanesAsync()
        {
            var lista = new List<(string, int)>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var sql = @"SELECT ISNULL(p.nombre, 'Sin Plan') AS nombre_plan, COUNT(*) AS cnt
                            FROM Usuario u
                            LEFT JOIN Planes p ON p.id_plan = u.id_plan
                            WHERE u.rol = 'estudiante' AND u.activo = 1
                            GROUP BY ISNULL(p.nombre, 'Sin Plan')
                            ORDER BY cnt DESC";
                var cmd = new SqlCommand(sql, conn);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    lista.Add((r.GetString(0), r.GetInt32(1)));
            }
            catch { }
            return lista;
        }

        /// <summary>Estudiantes en riesgo: inactivos 7+ días O con habilidad <0.7 en cualquier área.</summary>
        public static async Task<List<(int idUsuario, string nombre, string motivo, int diasInactivo)>> GetEstudiantesEnRiesgoAsync(int tope = 10)
        {
            var lista = new List<(int, string, string, int)>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureHabilidadTablaAsync(conn);

                // Top estudiantes inactivos: tienen registro de actividad y la última fue hace 7+ días
                var sql = @"
                    SELECT TOP (@tope)
                        u.id_usuario,
                        u.nombre + ' ' + u.apellido AS full_name,
                        DATEDIFF(DAY, MAX(h.fecha_realizada), GETDATE()) AS dias_inactivo
                    FROM Usuario u
                    LEFT JOIN HistorialActividad h ON h.id_usuario = u.id_usuario AND h.completada = 1
                    WHERE u.rol = 'estudiante' AND u.activo = 1
                    GROUP BY u.id_usuario, u.nombre, u.apellido
                    HAVING MAX(h.fecha_realizada) IS NULL OR DATEDIFF(DAY, MAX(h.fecha_realizada), GETDATE()) >= 7
                    ORDER BY dias_inactivo DESC";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@tope", tope);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    int id = r.GetInt32(0);
                    string nombre = r.GetString(1);
                    int dias = r.IsDBNull(2) ? 999 : r.GetInt32(2);
                    string motivo = dias >= 999 ? "Nunca ha practicado"
                                  : dias >= 14 ? "Inactivo " + dias + " días"
                                  : "Sin actividad reciente";
                    lista.Add((id, nombre, motivo, dias));
                }
            }
            catch { }
            return lista;
        }

        private static async Task SeedPreguntasEducativasAsync(SqlConnection conn)
        {
            var countCmd = new SqlCommand("SELECT COUNT(*) FROM PreguntaEducativa", conn);
            int qCount = (int)(await countCmd.ExecuteScalarAsync() ?? 0);
            if (qCount > 0) return;

            var conceptMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var getConcepts = new SqlCommand("SELECT id_concepto, nombre FROM ConceptoEducativo", conn);
            using (var r = await getConcepts.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    conceptMap[r.GetString(1)] = r.GetInt32(0);
                }
            }

            var cmds = new List<string>();

            // 1. Suma básica
            if (conceptMap.TryGetValue("Suma básica", out int idSuma))
            {
                var preguntas = new[]
                {
                    ("¿Cuánto es 7 + 8?",      "15", "14", "16", "13", "7 + 8 = 15 porque sumamos 7 y 8 unidades.", 1),
                    ("¿Cuánto es 15 + 23?",    "38", "37", "39", "40", "15 + 23 = 38. Suma las unidades: 5+3=8, decenas: 1+2=3.", 1),
                    ("¿Cuánto es 5 + 6?",      "11", "10", "12", "9", "5 + 6 = 11 porque al 5 le añadimos 6 unidades.", 1),
                    ("¿Cuánto es 9 + 4?",      "13", "12", "14", "11", "9 + 4 = 13 al sumar 9 y 4 unidades.", 1),
                    ("¿Cuánto es 12 + 15?",    "27", "26", "28", "25", "12 + 15 = 27. Sumamos unidades 2+5=7, decenas 1+1=2.", 1),
                    ("¿Cuánto es 8 + 9?",      "17", "16", "18", "15", "8 + 9 = 17. Es casi el doble de 8 (16) más 1.", 1),
                    ("¿Cuánto es 25 + 14?",    "39", "38", "40", "37", "25 + 14 = 39. Sumamos 5+4=9 y 2+1=3.", 1),
                    ("¿Cuánto es 50 + 40?",    "90", "80", "100", "70", "50 + 40 = 90. Sumando 5 y 4 decenas.", 1),
                    ("¿Cuánto es 35 + 27?",    "62", "61", "63", "52", "35 + 27 = 62. Unidades: 5+7=12 (llevo 1), decenas: 3+2+1=6.", 2),
                    ("¿Cuánto es 89 + 14?",    "103", "102", "104", "93", "89 + 14 = 103. Sumamos 9+4=13 y 8+1+1=10.", 2),
                    ("¿Cuánto es 120 + 250?",  "370", "360", "380", "350", "120 + 250 = 370. Decenas: 12 + 25 = 37.", 2),
                    ("¿Cuánto es 99 + 99?",    "198", "197", "199", "188", "99 + 99 = 198. Es lo mismo que 100 + 100 - 2.", 2),
                    ("¿Cuánto es 75 + 48?",    "123", "122", "124", "113", "75 + 48 = 123. Unidades: 5+8=13, decenas: 7+4+1=12.", 2),
                    ("¿Cuánto es 64 + 37?",    "101", "100", "102", "91", "64 + 37 = 101. Unidades: 4+7=11, decenas: 6+3+1=10.", 2),
                    ("¿Cuánto es 95 + 87?",    "182", "181", "183", "172", "95 + 87 = 182. Unidades: 5+7=12, decenas: 9+8+1=18.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idSuma}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 2. Resta básica
            if (conceptMap.TryGetValue("Resta básica", out int idResta))
            {
                var preguntas = new[]
                {
                    ("¿Cuánto es 10 - 4?",      "6", "5", "7", "4", "A 10 le quitamos 4 y nos quedan 6.", 1),
                    ("¿Cuánto es 18 - 9?",      "9", "8", "10", "7", "La resta de 18 menos 9 es igual a 9.", 1),
                    ("¿Cuánto es 25 - 12?",     "13", "14", "12", "11", "Restamos unidades 5-2=3 y decenas 2-1=1.", 1),
                    ("¿Cuánto es 30 - 15?",     "15", "10", "20", "25", "La mitad de 30 es 15, así que 30 - 15 es 15.", 1),
                    ("¿Cuánto es 14 - 8?",      "6", "7", "5", "8", "Si a 14 le quitas 8, te quedan 6 unidades.", 1),
                    ("¿Cuánto es 45 - 20?",     "25", "20", "30", "15", "Restamos 2 decenas a 45 y nos queda 25.", 1),
                    ("¿Cuánto es 60 - 30?",     "30", "20", "40", "50", "60 menos 30 decenas da como resultado 30.", 1),
                    ("¿Cuánto es 9 - 5?",       "4", "3", "5", "2", "Si tienes 9 manzanas y comes 5, te quedan 4.", 1),
                    ("¿Cuánto es 52 - 18?",     "34", "36", "44", "32", "52 - 18 = 34. Prestamos una de 10: 12-8=4 y 4-1=3.", 2),
                    ("¿Cuánto es 83 - 45?",     "38", "48", "35", "42", "83 - 45 = 38. Prestamos una de 10: 13-5=8 y 7-4=3.", 2),
                    ("¿Cuánto es 100 - 37?",    "63", "73", "53", "67", "100 menos 30 es 70, y menos 7 más es 63.", 2),
                    ("¿Cuánto es 142 - 58?",    "84", "94", "88", "74", "142 - 58 = 84. Prestamos para hacer 12-8=4 y 13-5=8.", 2),
                    ("¿Cuánto es 71 - 29?",     "42", "52", "48", "38", "71 - 29 = 42. Prestamos una de 10: 11-9=2 y 6-2=4.", 2),
                    ("¿Cuánto es 95 - 47?",     "48", "58", "46", "38", "95 - 47 = 48. Prestamos una de 10: 15-7=8 y 8-4=4.", 2),
                    ("¿Cuánto es 120 - 45?",    "75", "85", "65", "70", "120 - 45 = 75. Restar 40 a 120 da 80, y restar 5 da 75.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idResta}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 3. Multiplicación inicial
            if (conceptMap.TryGetValue("Multiplicación inicial", out int idMult))
            {
                var preguntas = new[]
                {
                    ("¿Cuánto es 2 x 3?",      "6", "5", "8", "4", "2 veces 3 es igual a 6 (3 + 3).", 1),
                    ("¿Cuánto es 5 x 2?",      "10", "12", "8", "15", "5 veces 2 es igual a 10 (2 + 2 + 2 + 2 + 2).", 1),
                    ("¿Cuánto es 3 x 3?",      "9", "6", "12", "8", "3 veces 3 es 9 (3 + 3 + 3 = 9).", 1),
                    ("¿Cuánto es 4 x 2?",      "8", "6", "10", "9", "4 veces 2 es igual a 8.", 1),
                    ("¿Cuánto es 10 x 5?",     "50", "40", "60", "30", "Multiplicar por 10 es agregar un cero al número: 50.", 1),
                    ("¿Cuánto es 1 x 9?",      "9", "1", "10", "0", "Cualquier número multiplicado por 1 es el mismo número.", 1),
                    ("¿Cuánto es 6 x 2?",      "12", "10", "14", "8", "El doble de 6 es igual a 12.", 1),
                    ("¿Cuánto es 8 x 2?",      "16", "14", "18", "12", "El doble de 8 es igual a 16.", 1),
                    ("¿Cuánto es 3 x 7?",      "21", "18", "24", "15", "3 veces 7 es igual a 21.", 2),
                    ("¿Cuánto es 4 x 6?",      "24", "20", "28", "18", "4 veces 6 es igual a 24.", 2),
                    ("¿Cuánto es 5 x 7?",      "35", "30", "40", "25", "5 veces 7 es igual a 35.", 2),
                    ("¿Cuánto es 8 x 4?",      "32", "28", "36", "30", "8 veces 4 es igual a 32.", 2),
                    ("¿Cuánto es 9 x 3?",      "27", "24", "30", "18", "9 veces 3 es igual a 27.", 2),
                    ("¿Cuánto es 6 x 8?",      "48", "46", "54", "42", "6 veces 8 es igual a 48.", 2),
                    ("¿Cuánto es 7 x 9?",      "63", "56", "72", "64", "7 veces 9 es igual a 63.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idMult}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 4. División básica
            if (conceptMap.TryGetValue("División básica", out int idDiv))
            {
                var preguntas = new[]
                {
                    ("¿Cuánto es 6 ÷ 2?",      "3", "2", "4", "1", "Repartir 6 objetos en 2 grupos iguales da 3 por grupo.", 1),
                    ("¿Cuánto es 10 ÷ 5?",     "2", "3", "4", "5", "Dividir 10 en 5 partes iguales nos da 2.", 1),
                    ("¿Cuánto es 8 ÷ 4?",      "2", "4", "3", "1", "Repartir 8 en 4 partes iguales da 2 por parte.", 1),
                    ("¿Cuánto es 12 ÷ 2?",     "6", "5", "7", "4", "La mitad de 12 es igual a 6.", 1),
                    ("¿Cuánto es 15 ÷ 3?",     "5", "4", "6", "3", "Repartir 15 en 3 partes da 5 porque 3 x 5 = 15.", 1),
                    ("¿Cuánto es 20 ÷ 5?",     "4", "3", "5", "6", "20 dividido entre 5 da 4 porque 5 x 4 = 20.", 1),
                    ("¿Cuánto es 9 ÷ 3?",      "3", "2", "4", "1", "9 dividido en 3 partes iguales da 3.", 1),
                    ("¿Cuánto es 16 ÷ 2?",     "8", "6", "7", "9", "La mitad de 16 es igual a 8.", 1),
                    ("¿Cuánto es 24 ÷ 4?",     "6", "5", "7", "8", "24 entre 4 es igual a 6 porque 4 x 6 = 24.", 2),
                    ("¿Cuánto es 35 ÷ 7?",     "5", "6", "4", "7", "35 dividido entre 7 da 5 porque 7 x 5 = 35.", 2),
                    ("¿Cuánto es 42 ÷ 6?",     "7", "6", "8", "5", "42 entre 6 es 7 porque 6 x 7 = 42.", 2),
                    ("¿Cuánto es 48 ÷ 8?",     "6", "7", "8", "5", "48 entre 8 es 6 porque 8 x 6 = 48.", 2),
                    ("¿Cuánto es 63 ÷ 9?",     "7", "6", "8", "9", "63 entre 9 es 7 porque 9 x 7 = 63.", 2),
                    ("¿Cuánto es 56 ÷ 7?",     "8", "7", "9", "6", "56 entre 7 es 8 porque 7 x 8 = 56.", 2),
                    ("¿Cuánto es 81 ÷ 9?",     "9", "8", "10", "7", "81 entre 9 es 9 porque 9 x 9 = 81.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idDiv}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 5. Resolución de problemas
            if (conceptMap.TryGetValue("Resolución de problemas", out int idProb))
            {
                var preguntas = new[]
                {
                    ("Si tengo 5 caramelos y me regalan 3, ¿cuántos tengo?", "8", "7", "9", "6", "Sumamos los 5 que tenías más los 3 nuevos: 5 + 3 = 8.", 1),
                    ("Había 10 pájaros en un árbol y volaron 4. ¿Cuántos quedan?", "6", "5", "7", "4", "Restamos los que volaron de los que había: 10 - 4 = 6.", 1),
                    ("Si compro 2 manzanas por $3 cada una, ¿cuánto pago?", "6", "5", "7", "8", "Multiplicamos la cantidad por el precio: 2 x 3 = 6.", 1),
                    ("Tengo 12 lápices y los reparto en partes iguales entre 3 amigos, ¿cuántos les doy?", "4", "3", "5", "2", "Dividimos el total de lápices entre los amigos: 12 ÷ 3 = 4.", 1),
                    ("En un parque hay 8 niños jugando y llegan 5 más. ¿Cuántos hay?", "13", "12", "14", "11", "Sumamos los niños que estaban más los que llegaron: 8 + 5 = 13.", 1),
                    ("Tenía una caja con 15 chocolates y me comí 5. ¿Cuántos quedan?", "10", "11", "9", "8", "Restamos los que te comiste: 15 - 5 = 10.", 1),
                    ("Una hormiga lleva 6 granos y otra lleva el doble. ¿Cuántos lleva la segunda?", "12", "10", "14", "8", "El doble de 6 es multiplicar por 2: 6 x 2 = 12.", 1),
                    ("Si tienes 4 bolsas y en cada una hay 5 canicas, ¿cuántas tienes en total?", "20", "15", "25", "10", "Multiplicamos bolsas por canicas por bolsa: 4 x 5 = 20.", 1),
                    ("Lucas tiene 50 pesos y compra un juguete de 27 pesos. ¿Cuánto le sobra?", "23", "33", "27", "25", "Restamos el costo del juguete del dinero total: 50 - 27 = 23.", 2),
                    ("Un autobús lleva 28 personas. En la parada bajan 12 y suben 9. ¿Cuántos quedan?", "25", "27", "29", "23", "Hacemos las operaciones en orden: 28 - 12 = 16, y luego 16 + 9 = 25.", 2),
                    ("Tres amigos compraron una pizza por $150 y pagaron a partes iguales. ¿Cuánto pagó cada uno?", "50", "40", "60", "45", "Dividimos el costo total entre los tres amigos: 150 ÷ 3 = 50.", 2),
                    ("Sofía leyó 15 páginas el lunes y 23 el martes. Si el libro tiene 60, ¿cuántas le faltan?", "22", "24", "18", "38", "Sumamos lo leído: 15+23=38. Restamos del total: 60-38=22.", 2),
                    ("Si una caja de colores cuesta $45 y pagas con un billete de $100, ¿cuánto cambio recibes?", "55", "65", "45", "50", "Restamos el costo de los colores de la cantidad pagada: 100 - 45 = 55.", 2),
                    ("Un tren hace 3 viajes al día y lleva 80 pasajeros por viaje. ¿Cuántos lleva en total?", "240", "180", "300", "200", "Multiplicamos los viajes por los pasajeros por viaje: 3 x 80 = 240.", 2),
                    ("Para un huerto escolar se compraron 6 filas de 12 plantas cada una. ¿Cuántas plantas hay?", "72", "62", "82", "60", "Multiplicamos las filas por las plantas por fila: 6 x 12 = 72.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idProb}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 6. Gramática
            if (conceptMap.TryGetValue("Gramática", out int idGram))
            {
                var preguntas = new[]
                {
                    ("¿Cuál palabra es un sustantivo en la oración: 'El perro ladra'?", "perro", "ladra", "El", "muy", "Los sustantivos son palabras que nombran personas, animales o cosas.", 1),
                    ("En 'Ana lee un libro interesante', ¿cuál es el verbo?", "lee", "Ana", "libro", "interesante", "El verbo expresa la acción realizada, en este caso 'lee'.", 1),
                    ("¿Cuál palabra de las siguientes es un adjetivo?", "bonito", "correr", "mesa", "ayer", "Los adjetivos describen cualidades o características de los sustantivos.", 1),
                    ("En 'El coche rojo es rápido', ¿cuál es el sujeto?", "El coche rojo", "es rápido", "rojo", "coche", "El sujeto es la persona, animal o cosa de la que se habla en la oración.", 1),
                    ("¿Cuál signo se escribe al final de una oración completa?", "Punto", "Coma", "Dos puntos", "Comillas", "El punto final indica que una oración o párrafo ha terminado.", 1),
                    ("El femenino de la palabra 'actor' es:", "actriz", "actora", "actrice", "autora", "El femenino del sustantivo 'actor' es irregular: 'actriz'.", 1),
                    ("El plural de 'pez' es:", "peces", "pezs", "pezes", "pecesitas", "Las palabras que terminan en 'z' cambian la 'z' por 'c' y agregan 'es' para formar el plural.", 1),
                    ("Identifica el artículo en: 'Una manzana roja'", "Una", "manzana", "roja", "deliciosa", "'Una' es un artículo indefinido femenino singular.", 1),
                    ("En 'Nosotros fuimos al parque ayer', ¿cuál es el pronombre?", "Nosotros", "fuimos", "parque", "ayer", "'Nosotros' es un pronombre personal de primera persona del plural.", 2),
                    ("En 'Ellos cantan alegremente', ¿qué tipo de palabra es 'alegremente'?", "Adverbio", "Adjetivo", "Verbo", "Sustantivo", "Es un adverbio de modo, describe cómo realizan la acción del verbo.", 2),
                    ("En 'El gato negro duerme en el sillón', ¿cuál es el predicado?", "duerme en el sillón", "El gato negro", "en el sillón", "duerme", "El predicado es todo lo que se dice del sujeto en la oración.", 2),
                    ("¿Cuál oración está escrita correctamente?", "Ellos van a la escuela.", "Ellos va a la escuela.", "Ellos van a la escuela", "ellos van a la escuela.", "La oración debe iniciar con mayúscula, concordar en número y cerrar con punto.", 2),
                    ("¿Cuál de estas palabras es esdrújula?", "teléfono", "computadora", "canción", "árbol", "Las palabras esdrújulas se acentúan siempre en la antepenúltima sílaba.", 2),
                    ("El sinónimo de la palabra 'rápido' es:", "veloz", "lento", "fuerte", "pequeño", "Los sinónimos son palabras que tienen un significado similar.", 2),
                    ("En la frase '¡Qué alegría verte!', ¿qué tipo de signos se usan?", "Exclamación", "Interrogación", "Puntos suspensivos", "Paréntesis", "Los signos de exclamación expresan emociones fuertes como alegría.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idGram}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 7. Vocabulario
            if (conceptMap.TryGetValue("Vocabulario", out int idVoc))
            {
                var preguntas = new[]
                {
                    ("El antónimo de la palabra 'alto' es:", "bajo", "grande", "delgado", "fuerte", "El antónimo es la palabra que significa lo contrario; lo opuesto a alto es bajo.", 1),
                    ("¿Qué significa la palabra 'veloz'?", "Que va muy rápido", "Que es muy pesado", "Que duerme mucho", "Que es de color azul", "'Veloz' describe a algo que se desplaza a gran velocidad o rapidez.", 1),
                    ("Un sinónimo para la palabra 'triste' es:", "apenado", "alegre", "enojado", "asustado", "'Apenado' es un sinónimo porque comparte el significado de tristeza.", 1),
                    ("¿Qué palabra significa lo contrario de 'limpio'?", "sucio", "ordenado", "mojado", "oscuro", "Lo contrario u opuesto a estar limpio es estar sucio.", 1),
                    ("¿Qué es un 'bosque'?", "Un lugar con muchos árboles", "Un animal salvaje", "Un tipo de comida", "Un medio de transporte", "Un bosque es un ecosistema densamente poblado por árboles y vegetación.", 1),
                    ("La palabra 'gigante' se refiere a algo que es:", "Extremadamente grande", "Muy pequeño", "De color verde", "Muy ruidoso", "'Gigante' califica a algo que excede con creces el tamaño común.", 1),
                    ("El antónimo de 'caliente' es:", "frío", "tibio", "dulce", "seco", "Lo opuesto a la alta temperatura (caliente) es la baja (frío).", 1),
                    ("¿Qué significa 'compartir'?", "Dividir o repartir algo con otros", "Guardar todo para uno", "Romper un juguete", "Pelear por un dulce", "Compartir es dar a otros parte de lo que uno tiene para disfrutarlo juntos.", 1),
                    ("¿Qué significa la palabra 'perseverar'?", "Seguir intentando con constancia", "Rendirse al primer fallo", "Enojarse rápidamente", "Dormir por muchas horas", "'Perseverar' es mantenerse firme y constante en la consecución de una meta.", 2),
                    ("La palabra 'solidaridad' se relaciona con:", "Ayudar a los demás", "Comprar juguetes nuevos", "Ganar una carrera", "Escribir un libro", "La solidaridad es el apoyo e interés mutuo y desinteresado por el prójimo.", 2),
                    ("¿Qué significa el término 'efímero'?", "Que dura muy poco tiempo", "Que es para siempre", "Que brilla mucho", "Que huele muy bien", "'Efímero' describe algo pasajero que tiene una duración muy breve.", 2),
                    ("El antónimo de la palabra 'gélido' es:", "caliente", "helado", "frío", "templado", "'Gélido' significa sumamente frío; por ende, su antónimo es caliente.", 2),
                    ("¿Qué significa la palabra 'astuto'?", "Habilidoso para evitar el engaño", "Que tiene mucha fuerza", "Que camina despacio", "Que olvida las cosas", "Una persona astuta es inteligente y rápida para resolver situaciones difíciles.", 2),
                    ("Un sinónimo de 'generoso' es:", "desprendido", "tacaño", "egoísta", "amable", "Alguien generoso comparte lo suyo, es decir, es desprendido con sus bienes.", 2),
                    ("¿Qué significa la palabra 'huerto'?", "Terreno pequeño para cultivar plantas", "Un tipo de herramienta", "Un árbol frutal", "Una fruta dulce", "Un huerto es un espacio destinado al cultivo de verduras, legumbres y frutas.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idVoc}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 8. Fluidez lectora
            if (conceptMap.TryGetValue("Fluidez lectora", out int idFlu))
            {
                var preguntas = new[]
                {
                    ("Lee rápido: ¿Cuál de estas palabras está bien escrita?", "biblioteca", "bilioteca", "bibliotca", "bibloteca", "'Biblioteca' contiene la sílaba trabada 'bli' y es la forma correcta.", 1),
                    ("Completa la frase de forma lógica: 'El pájaro vuela en el...'", "cielo", "mar", "suelo", "río", "Los pájaros vuelan a través del aire, por lo que el cielo es lo correcto.", 1),
                    ("¿Qué palabra rima con 'canción'?", "corazón", "cantar", "música", "ruido", "'Canción' y 'corazón' terminan con el mismo sonido en la última sílaba.", 1),
                    ("Completa: 'Los peces nadan en el...'", "agua", "bosque", "cielo", "desierto", "El hábitat natural de los peces es el medio acuático (agua).", 1),
                    ("¿Cuál es la palabra intrusa en esta lista de animales?", "manzana", "perro", "gato", "elefante", "'Manzana' es una fruta, mientras que los demás son animales.", 1),
                    ("Si lees 'El tren corre rápido', ¿de qué se habla?", "Del tren", "De correr", "De la velocidad", "De la vía", "El sujeto de la oración es 'El tren', sobre el cual se dice que corre rápido.", 1),
                    ("Completa: 'El sol brilla durante el...'", "día", "noche", "invierno", "sueño", "La luz solar es la que caracteriza la claridad durante el día.", 1),
                    ("Lee rápido: ¿Cuál palabra rima con 'gato'?", "pato", "perro", "ratón", "casa", "'Gato' y 'pato' terminan en '-ato', creando una rima consonante.", 1),
                    ("Ordena mentalmente y responde la palabra faltante: 'La ___ de mi casa es roja.'", "puerta", "volar", "caminando", "dulce", "El único sustantivo femenino singular lógico es 'puerta'.", 2),
                    ("Completa: 'A pesar de la lluvia, nosotros...'", "salimos con paraguas", "volamos sin alas", "nadamos en la tierra", "dormimos corriendo", "Es la opción con coherencia y sentido lógico y seguro ante la lluvia.", 2),
                    ("¿Cuál palabra completa mejor: 'El científico realiza un...'", "experimento", "dibujo", "almuerzo", "salto", "Los científicos se dedican a la investigación y a los experimentos.", 2),
                    ("Completa coherentemente: 'Si estudias con dedicación, seguro...'", "aprenderás mucho", "olvidarás todo", "reprobarás el examen", "te dormirás temprano", "Estudiar con esfuerzo se traduce lógicamente en un buen aprendizaje.", 2),
                    ("¿Cuál es la palabra que tiene 4 sílabas?", "mariposa", "computadora", "sol", "ventana", "'Ma-ri-po-sa' tiene exactamente 4 sílabas fonéticas.", 2),
                    ("Completa la idea: 'El semáforo en rojo indica que los autos deben...'", "detenerse", "avanzar", "correr", "girar", "La luz roja del semáforo es la señal universal para detener el tráfico.", 2),
                    ("Completa: 'El agricultor cosecha el trigo en el...'", "campo", "mar", "espacio", "cielo", "El campo es la zona de cultivo agrícola por excelencia.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idFlu}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 9. Seres vivos
            if (conceptMap.TryGetValue("Seres vivos", out int idSeres))
            {
                var preguntas = new[]
                {
                    ("¿Cuál de los siguientes es un ser vivo?", "Una planta", "Una roca", "Un lápiz", "Una nube", "Las plantas nacen, crecen, se reproducen y mueren, son seres vivos.", 1),
                    ("¿Qué necesitan las plantas para vivir y hacer fotosíntesis?", "Luz del sol y agua", "Tierra y oscuridad", "Viento y frío", "Piedras y arena", "La luz solar, el agua y el dióxido de carbono son esenciales.", 1),
                    ("¿Cuál de estos animales es un mamífero?", "El perro", "El pez", "La mariposa", "El sapo", "Los mamíferos nacen del vientre materno y se alimentan de leche.", 1),
                    ("¿Cómo se desplazan los pájaros?", "Volando con sus alas", "Nadando con aletas", "Arrastrándose", "Saltando con una pata", "La mayoría de las aves usan sus alas y el aire para volar.", 1),
                    ("¿Cuál de los siguientes no es un ser vivo?", "Un coche", "Un árbol", "Un pájaro", "Una hormiga", "El coche es un objeto inerte fabricado por el hombre.", 1),
                    ("¿De dónde nacen los pollitos?", "De un huevo", "Del vientre de su mamá", "De una planta", "Del agua", "Las aves son animales ovíparos que nacen a partir de huevos.", 1),
                    ("¿Qué parte de la planta absorbe el agua del suelo?", "La raíz", "La flor", "Las hojas", "El tallo", "La raíz sujeta a la planta y absorbe agua y nutrientes de la tierra.", 1),
                    ("¿Qué tipo de animal es la rana?", "Anfibio", "Mamífero", "Reptil", "Ave", "Las ranas son anfibios que viven parte de su vida en el agua y parte en tierra.", 1),
                    ("¿Qué proceso permite a las plantas fabricar su propio alimento?", "Fotosíntesis", "Respiración celular", "Polinización", "Digestión", "La fotosíntesis transforma agua, sales y luz en nutrientes.", 2),
                    ("¿Qué función cumplen las hojas en una planta?", "Respirar y hacer la fotosíntesis", "Sostener la planta", "Absorber el agua", "Producir semillas", "Las hojas son los órganos encargados de la respiración y fotosíntesis.", 2),
                    ("¿Qué es un animal herbívoro?", "Un animal que come plantas", "Un animal que come carne", "Un animal que come de todo", "Un animal que no come", "Los herbívoros basan su dieta en el consumo de productores (plantas).", 2),
                    ("Los animales que comen tanto plantas como carne son:", "omnívoros", "herbívoros", "carnívoros", "insectívoros", "Los seres omnívoros tienen una dieta variada de origen animal y vegetal.", 2),
                    ("¿Qué grupo de animales tiene el cuerpo cubierto de escamas y respira por branquias?", "Los peces", "Los reptiles", "Los mamíferos", "Los anfibios", "Los peces son vertebrados acuáticos con escamas y branquias.", 2),
                    ("¿Por qué son importantes las abejas para las flores?", "Porque ayudan a la polinización", "Porque se comen las hojas", "Porque hacen nidos en ellas", "Porque les dan agua", "Las abejas transportan el polen, permitiendo que las flores se reproduzcan.", 2),
                    ("¿Qué diferencia principal hay entre animales vertebrados e invertebrados?", "Los vertebrados tienen esqueleto interno", "Los vertebrados vuelan", "Los invertebrados son más grandes", "Los invertebrados tienen plumas", "Los vertebrados poseen columna vertebral y huesos internos.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idSeres}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 10. El sistema solar
            if (conceptMap.TryGetValue("El sistema solar", out int idSolar))
            {
                var preguntas = new[]
                {
                    ("¿Cuál es la estrella en el centro del sistema solar?", "El Sol", "La Luna", "Estre Polar", "Sirio", "El Sol es la estrella central a cuyo alrededor giran todos los planetas.", 1),
                    ("¿En qué planeta vivimos nosotros?", "La Tierra", "Marte", "Venus", "Júpiter", "Nuestro planeta es la Tierra, el tercero desde el Sol.", 1),
                    ("¿Qué planeta es conocido como el 'Planeta Rojo'?", "Marte", "Mercurio", "Saturno", "Neptuno", "Marte tiene una superficie rica en óxido de hierro que lo hace lucir rojo.", 1),
                    ("¿Cuál es el planeta más grande de nuestro sistema solar?", "Júpiter", "Saturno", "Tierra", "Urano", "Júpiter es un gigante gaseoso y el de mayor volumen de todos.", 1),
                    ("¿Qué planeta tiene anillos hermosos y muy visibles?", "Saturno", "Júpiter", "Neptuno", "Venus", "Saturno destaca por sus espectaculares y brillantes anillos.", 1),
                    ("¿Cuál es el satélite natural de la Tierra?", "La Luna", "El Sol", "Fobos", "Titán", "La Luna es el único satélite natural que orbita la Tierra.", 1),
                    ("¿Cuántos planetas forman el sistema solar principal?", "8", "9", "7", "10", "Desde 2006, la Unión Astronómica reconoce 8 planetas principales.", 1),
                    ("¿Cuál es el planeta más cercano al Sol?", "Mercurio", "Venus", "Tierra", "Marte", "Mercurio es el primer planeta en orden de distancia al Sol.", 1),
                    ("¿Cuánto tiempo tarda la Tierra en dar una vuelta completa al Sol?", "365 días (un año)", "24 horas", "30 días", "12 horas", "El movimiento de traslación de la Tierra dura aproximadamente un año.", 2),
                    ("¿Qué planeta es el más cálido debido a su densa atmósfera?", "Venus", "Mercurio", "Marte", "Júpiter", "Venus atrapa el calor solar debido a su densísima atmósfera.", 2),
                    ("¿Cuál de los siguientes es un planeta enano?", "Plutón", "Neptuno", "Urano", "Mercurio", "Plutón fue reclasificado como planeta enano en el año 2006.", 2),
                    ("¿Qué planeta es el más lejano del Sol en el sistema solar?", "Neptuno", "Urano", "Saturno", "Plutón", "Neptuno es el octavo y último planeta en la órbita solar.", 2),
                    ("¿Qué movimiento de la Tierra causa el día y la noche?", "Rotación", "Traslación", "Nutación", "Órbita", "La Tierra gira sobre su propio eje (rotación) cada 24 horas.", 2),
                    ("¿De qué están hechos principalmente los cometas?", "Hielo, polvo y rocas", "Fuego y lava", "Solo gas helio", "Metal fundido", "Los cometas son cuerpos helados que al acercarse al sol forman una cola.", 2),
                    ("¿Qué es la gravedad?", "La fuerza que atrae los cuerpos entre sí", "El viento del espacio", "La luz de las estrellas", "El movimiento de los planetas", "La gravedad es la atracción invisible que ejercen las masas sobre otras.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idSolar}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 11. Animales y hábitats
            if (conceptMap.TryGetValue("Animales y hábitats", out int idAnim))
            {
                var preguntas = new[]
                {
                    ("¿Dónde viven los peces de forma natural?", "En el agua", "En los árboles", "En el desierto", "En la tierra", "Los peces son animales acuáticos y necesitan el agua para respirar.", 1),
                    ("¿Cuál es el hábitat de un camello?", "El desierto", "El bosque polar", "La selva tropical", "El océano", "Los camellos se adaptan a la escasez de agua típica del desierto.", 1),
                    ("Un animal que vive en la selva tropical es:", "El mono", "El oso polar", "El pingüino", "El camello", "Los monos viven en los árboles de las frondosas selvas.", 1),
                    ("¿Qué tipo de hábitat es el océano?", "Acuático", "Terrestre", "Aéreo", "Desértico", "El océano está compuesto por agua salada, es un hábitat acuático.", 1),
                    ("¿Dónde hace su nido un pájaro de forma común?", "En las ramas de los árboles", "Bajo la tierra", "En el fondo del mar", "En las nubes", "Las aves construyen nidos en zonas elevadas para proteger a sus crías.", 1),
                    ("¿Qué animal vive en las zonas más frías del planeta (Polos)?", "El oso polar", "El león", "La jirafa", "El elefante", "El oso polar está adaptado con grasa y pelaje al frío extremo del Polo Norte.", 1),
                    ("¿Qué comen los animales carnívoros?", "La carne de otros animales", "Plantas y frutas", "Solo semillas", "Piedras y tierra", "Los carnívoros se alimentan de la materia orgánica de otros animales.", 1),
                    ("¿Qué es un hábitat?", "El lugar físico donde vive una especie", "La comida de un animal", "El nombre de una planta", "Una estación del año", "Un hábitat reúne las condiciones necesarias para la vida de un organismo.", 1),
                    ("¿Cómo se adaptan los animales al frío extremo de la tundra?", "Con pelaje grueso y capas de grasa", "Teniendo la piel muy delgada", "Cambiando de color a rojo", "Volando sin detenerse", "Las capas de grasa aislante y el pelo denso retienen el calor.", 2),
                    ("¿Qué característica define a un animal en peligro de extinción?", "Que quedan muy pocos ejemplares vivos", "Que corre muy rápido", "Que vive en el agua", "Que es doméstico", "La extinción significa la desaparición total; en peligro quedan pocos.", 2),
                    ("¿Qué es la migración en los animales?", "El viaje estacional a otras zonas", "El sueño de invierno", "El cambio de pelaje", "La búsqueda de pareja", "Migrar es desplazarse a climas más favorables o por aliento.", 2),
                    ("¿Cuál de estas opciones describe la hibernación?", "Un estado de sueño profundo para ahorrar energía", "El nacimiento de las crías", "La caza nocturna", "El juego en grupo", "La hibernación permite sobrevivir al invierno bajando el ritmo vital.", 2),
                    ("¿Qué tipo de hábitat tiene temperaturas extremas y muy poca agua?", "El desierto", "La sabana", "El bosque templado", "La pradera", "El desierto es árido y presenta una gran oscilación térmica.", 2),
                    ("¿Qué son los animales descomponedores en un hábitat?", "Organismos que reciclan materia orgánica muerta", "Los depredadores más grandes", "Las plantas verdes", "Los que destruyen el suelo", "Hongos y bacterias descomponen restos, devolviendo nutrientes al suelo.", 2),
                    ("¿Qué es el camuflaje?", "La habilidad de confundirse con el entorno", "Correr a gran velocidad", "Hacer sonidos fuertes", "Tener crías en huevos", "El camuflaje oculta a los animales de depredadores o presas.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idAnim}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 12. Cuerpo humano
            if (conceptMap.TryGetValue("Cuerpo humano", out int idCuerpo))
            {
                var preguntas = new[]
                {
                    ("¿Qué órgano bombea la sangre a todo el cuerpo?", "El corazón", "El cerebro", "El pulmón", "El estómago", "El corazón es un músculo hueco que actúa como bomba del sistema circulatorio.", 1),
                    ("¿Con qué órgano pensamos y controlamos nuestras acciones?", "El cerebro", "El corazón", "El hígado", "Los pulmones", "El cerebro procesa la información y dirige el sistema nervioso.", 1),
                    ("¿Para qué sirven los pulmones?", "Para respirar aire", "Para digerir la comida", "Para mover los brazos", "Para filtrar la sangre", "Los pulmones realizan el intercambio de gases (oxígeno por dióxido).", 1),
                    ("¿Cuántos sentidos principales tenemos los humanos?", "5", "4", "6", "3", "Los sentidos son: vista, oído, olfato, gusto y tacto.", 1),
                    ("¿Cuál es el órgano del sentido de la vista?", "Los ojos", "Las orejas", "La nariz", "La lengua", "Los ojos captan los estímulos luminosos de nuestro entorno.", 1),
                    ("¿Qué estructura dura sostiene nuestro cuerpo y protege los órganos?", "Los huesos (esqueleto)", "Los músculos", "La piel", "Las venas", "El esqueleto da soporte rígido y protección a zonas delicadas.", 1),
                    ("¿Qué órgano usamos para saborear los alimentos?", "La lengua", "Los dientes", "La nariz", "Los labios", "La lengua posee papilas gustativas que identifican los sabores.", 1),
                    ("¿Qué órgano recubre y protege todo el exterior del cuerpo humano?", "La piel", "El músculo", "El hueso", "El cabello", "La piel es el órgano más extenso y es nuestra barrera protectora.", 1),
                    ("¿Qué función cumplen los riñones en el cuerpo?", "Filtrar los desechos de la sangre", "Producir el oxígeno", "Digieren las grasas", "Controlar los movimientos", "Los riñones filtran toxinas y agua del torrente sanguíneo.", 2),
                    ("¿Cómo se llama el proceso de triturar y procesar los alimentos?", "Digestión", "Respiración", "Circulación", "Excreción", "La digestión transforma la comida en nutrientes aprovechables.", 2),
                    ("¿Qué hacen los glóbulos rojos de la sangre?", "Transportan el oxígeno", "Combaten las infecciones", "Detienen las hemorragias", "Le dan sabor a la sangre", "Contienen hemoglobina, que se une al oxígeno para distribuirlo.", 2),
                    ("¿Cuál es el músculo que movemos voluntariamente al doblar el brazo?", "El bíceps", "El corazón", "El estómago", "El diafragma", "El bíceps es un músculo esquelético de control voluntario.", 2),
                    ("¿Dónde se realiza la mayor parte de la absorción de nutrientes?", "En el intestino delgado", "En el estómago", "En la boca", "En el colon", "Las vellosidades del intestino delgado absorben los nutrientes digeridos.", 2),
                    ("¿Qué sistema se encarga de defendernos de los virus y bacterias?", "El sistema inmunológico", "El sistema digestivo", "El sistema óseo", "El sistema endocrino", "El sistema inmune combate agentes patógenos externos.", 2),
                    ("¿Cuál es la función del diafragma?", "Ayudar en la respiración", "Bombear la sangre", "Pensar rápido", "Proteger el estómago", "El diafragma es el principal músculo involucrado en la inhalación.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idCuerpo}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 13. Colores primarios
            if (conceptMap.TryGetValue("Colores primarios", out int idCol))
            {
                var preguntas = new[]
                {
                    ("¿Cuáles son los tres colores primarios?", "Rojo, azul y amarillo", "Verde, naranja y violeta", "Blanco, negro y gris", "Rosa, celeste y marrón", "Los colores primarios son puros y no proceden de ninguna mezcla.", 1),
                    ("Si mezclas amarillo y azul, ¿qué color obtienes?", "Verde", "Naranja", "Morado", "Marrón", "El verde es el color secundario que surge de unir azul y amarillo.", 1),
                    ("Si mezclas rojo y amarillo, ¿qué color obtienes?", "Naranja", "Verde", "Morado", "Rosa", "El naranja es el secundario que surge de unir rojo y amarillo.", 1),
                    ("Si mezclas azul y rojo, ¿qué color obtienes?", "Morado (violeta)", "Verde", "Naranja", "Gris", "El morado es el secundario que surge de unir azul y rojo.", 1),
                    ("¿Cuál es un color secundario?", "Verde", "Rojo", "Azul", "Amarillo", "Los secundarios se logran mezclando dos colores primarios.", 1),
                    ("El color de la manzana madura común es:", "Rojo", "Azul", "Morado", "Negro", "El rojo es el color característico de la manzana madura.", 1),
                    ("¿Qué color se asocia con el cielo despejado?", "Azul", "Rojo", "Amarillo", "Verde", "La dispersión de la luz solar hace ver el cielo azul.", 1),
                    ("¿Cuál es el color del plátano maduro?", "Amarillo", "Rojo", "Azul", "Naranja", "El amarillo es el pigmento que toma el plátano al madurar.", 1),
                    ("¿Qué son los colores complementarios?", "Los opuestos en el círculo cromático", "Los que se parecen mucho", "Los que no tienen brillo", "El blanco y el negro", "Los complementarios se sitúan frente a frente en la rueda de color.", 2),
                    ("¿Cuál es el color complementario del azul?", "Naranja", "Verde", "Morado", "Rojo", "El naranja es la mezcla de los otros dos primarios (rojo y amarillo).", 2),
                    ("¿Qué color se forma al mezclar los tres colores primarios?", "Marrón o gris oscuro", "Blanco brillante", "Celeste claro", "Rosa pastel", "La mezcla sustractiva de los tres primarios tiende al negro/marrón.", 2),
                    "Los colores cálidos transmiten energía y calor. ¿Cuál es uno?".Split('?').Select(x => ("¿Cuál es un color cálido?", "Rojo", "Azul", "Verde", "Violeta", "El rojo, naranja y amarillo son los colores del fuego y el calor.", 2)).First(),
                    ("¿Cuál de estos es un color frío?", "Azul", "Naranja", "Rojo", "Amarillo", "El azul, verde y morado se asocian con el agua, hielo y follaje.", 2),
                    ("¿Cómo se llaman los colores que tienen mucho blanco agregado?", "Colores pastel", "Colores primarios", "Colores oscuros", "Colores puros", "Los tonos pastel son suaves y tienen alta luminosidad.", 2),
                    ("¿Qué color neutro se obtiene mezclando blanco y negro?", "Gris", "Marrón", "Azul", "Rojo", "El gris es la escala de grises pura entre la ausencia y total luz.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idCol}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 14. Reconocimiento de patrones visuales
            if (conceptMap.TryGetValue("Reconocimiento de patrones visuales", out int idPat))
            {
                var preguntas = new[]
                {
                    ("¿Qué figura sigue en el patrón: Círculo, Cuadrado, Círculo, Cuadrado...?", "Círculo", "Cuadrado", "Triángulo", "Estrella", "El patrón se repite alternando entre Círculo y Cuadrado.", 1),
                    ("Si la secuencia es: rojo, azul, rojo, azul... ¿qué color va después?", "rojo", "azul", "amarillo", "verde", "La secuencia alterna círculos de color rojo y azul.", 1),
                    ("¿Qué forma tiene una pelota de fútbol de forma general?", "Esférica", "Cuadrada", "Triangular", "Rectangular", "Las pelotas de juego común son esferas perfectas.", 1),
                    ("Si una serie es: Sol, Luna, Sol, Luna... ¿qué sigue?", "Sol", "Luna", "Estrella", "Nube", "La serie repite los dos elementos en el mismo orden.", 1),
                    ("¿Qué figura geométrica tiene tres esquinas o vértices?", "Un triángulo", "Un cuadrado", "Un círculo", "Un rectángulo", "El prefijo 'tri-' indica tres; el triángulo tiene 3 lados y 3 ángulos.", 1),
                    ("¿Cuál es la figura diferente en este grupo: Círculo, Esfera, Óvalo, Cubo?", "Cubo", "Círculo", "Esfera", "Óvalo", "El cubo tiene caras cuadradas y planas, a diferencia de las curvas.", 1),
                    ("Si el patrón visual es: arriba, arriba, abajo, arriba, arriba... ¿qué sigue?", "abajo", "arriba", "izquierda", "derecha", "El patrón consiste en dos flechas arriba y una abajo.", 1),
                    ("Identifica el objeto plano de dos dimensiones entre los siguientes:", "Una hoja de papel", "Una pelota", "Una caja de cartón", "Un dado", "La hoja de papel tiene un grosor despreciable, es bidimensional.", 1),
                    ("Si una secuencia es: 1 cuadrado, 2 cuadrados, 3 cuadrados... ¿qué sigue?", "4 cuadrados", "3 cuadrados", "5 cuadrados", "1 cuadrado", "El patrón consiste en sumar un elemento más cada vez.", 2),
                    ("En un tablero de ajedrez, ¿qué patrón de colores tienen las casillas?", "Alternadas blancas y negras", "Todas grises", "Líneas rojas y azules", "Círculos concéntricos", "El ajedrez se compone de casillas alternadas claras y oscuras.", 2),
                    ("¿Qué patrón simétrico tiene una mariposa?", "Sus dos alas son idénticas en espejo", "Un ala es más grande que otra", "Tiene colores de un solo lado", "No tiene patrón", "La simetría bilateral hace que el lado izquierdo sea igual al derecho.", 2),
                    ("Si la secuencia es: Grande, Mediano, Pequeño, Grande, Mediano... ¿qué sigue?", "Pequeño", "Grande", "Mediano", "Gigante", "La secuencia sigue un orden decreciente de tamaño y se repite.", 2),
                    ("¿Qué patrón de líneas tiene una cebra?", "Rayas verticales negras y blancas", "Lunares de colores", "Líneas curvas amarillas", "Cuadros escoceses", "Las cebras poseen un icónico patrón de rayas verticales bi-tono.", 2),
                    ("Si doblamos un papel cuadrado por la mitad uniendo lados opuestos, ¿qué figura se forma?", "Un rectángulo", "Un círculo", "Un círculo perfecto", "Un pentágono", "Al doblar un cuadrado uniendo lados opuestos formamos un rectángulo.", 2),
                    ("Secuencia: 1 estrella, 2 círculos, 1 estrella, 2 círculos... ¿qué sigue?", "1 estrella", "2 estrellas", "1 círculo", "2 círculos", "El patrón consiste en alternar 1 estrella y luego 2 círculos.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idPat}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 15. Identificación de emociones
            if (conceptMap.TryGetValue("Identificación de emociones", out int idEmo))
            {
                var preguntas = new[]
                {
                    ("¿Cómo se siente alguien que tiene una gran sonrisa y salta de alegría?", "Feliz", "Triste", "Enojado", "Asustado", "La sonrisa y la alta energía son indicadores típicos de felicidad.", 1),
                    ("Si a un niño se le cae su helado al suelo, ¿cómo se sentirá?", "Triste", "Feliz", "Enojado", "Sorprendido", "Perder algo agradable causa decepción y tristeza.", 1),
                    ("Si escuchas un ruido muy fuerte y desconocido a oscuras, sientes:", "Miedo", "Alegría", "Calma", "Aburrimiento", "El miedo es la reacción natural ante lo desconocido y posible peligro.", 1),
                    ("¿Qué emoción demuestras si frunces el ceño y cruzas los brazos molesto?", "Enojo", "Tristeza", "Vergüenza", "Felicidad", "Fruncir el ceño y la postura cerrada denotan frustración o enojo.", 1),
                    ("Si tu amigo te invita a jugar a su casa, ¿cómo te sientes?", "Alegre", "Aburrido", "Asustado", "Celoso", "Compartir tiempo de juego con amigos genera emociones positivas.", 1),
                    ("¿Qué emoción sentimos cuando nos dan un abrazo cálido?", "Amor y seguridad", "Miedo", "Enojo", "Tristeza", "El contacto físico afectivo libera hormonas de bienestar y calma.", 1),
                    ("Si ganas un premio por tu esfuerzo, ¿qué sientes?", "Orgullo y felicidad", "Tristeza", "Frustración", "Miedo", "Lograr una meta tras esforzarse genera autosatisfacción u orgullo.", 1),
                    ("Si te da vergüenza hablar en público, ¿cómo se ponen tus mejillas?", "Rojas (te sonrojas)", "Azules", "Blancas", "Verdes", "El aumento de flujo sanguíneo por vergüenza causa sonrojo.", 1),
                    ("Si respiras lento y profundo cuando estás nervioso, buscas sentir:", "Calma", "Más enojo", "Miedo", "Euforia", "La respiración profunda activa el sistema parasimpático para calmar.", 2),
                    ("¿Qué es la empatía ante las emociones de otros?", "Reconocer y comprender cómo se sienten", "Ignorar sus sentimientos", "Burlarse de su tristeza", "Sentir celos de su alegría", "La empatía nos conecta permitiendo comprender el sentir ajeno.", 2),
                    ("Si un compañero de clase está llorando solo, ¿cuál es una acción empática?", "Acercarse y preguntarle si necesita algo", "Salir corriendo", "Reírse en voz alta", "Decirle que deje de llorar", "Brindar apoyo y escucha respeta y valida su emoción.", 2),
                    ("Cuando sientes frustración porque un juego no te sale, ¿qué es mejor hacer?", "Tomar un descanso y respirar", "Romper el juguete", "Gritarle a los demás", "Llorar en el suelo", "Tomar una pausa ayuda a bajar la frustración para reintentar.", 2),
                    ("¿Cómo se llama la emoción de asombro ante algo inesperado?", "Sorpresa", "Enojo", "Aburrimiento", "Tristeza", "La sorpresa es una emoción corta gatillada por lo inesperado.", 2),
                    ("Sentir celos porque otro niño tiene un juguete nuevo es:", "Una emoción común que debemos aprender a gestionar", "Algo malo que nadie siente", "Un motivo para pelear", "Una razón para llorar", "Sentir celos es humano, lo importante es no actuar con hostilidad.", 2),
                    ("¿Qué beneficio tiene hablar de nuestras emociones con los padres?", "Nos ayuda a entenderlas y sentirnos aliviados", "Nos da más enojo", "Hace que nos castiguen", "No sirve para nada", "Expresar verbalmente lo que sentimos ordena la mente y desahoga.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idEmo}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 16. Habilidades sociales
            if (conceptMap.TryGetValue("Habilidades sociales", out int idSoc))
            {
                var preguntas = new[]
                {
                    ("¿Qué palabra de cortesía usamos al pedir un favor?", "Por favor", "Dámelo ya", "Oye tú", "Quiero eso", "Pedir 'por favor' es la base del respeto y cortesía social.", 1),
                    ("Si un compañero te presta un lápiz, ¿qué debes decirle?", "Gracias", "Es mío", "Toma", "Nada", "Agradecer reconoce y valora la ayuda y generosidad del otro.", 1),
                    ("Si dos niños quieren jugar con el mismo columpio, ¿qué es mejor?", "Turnarse un rato cada uno", "Pelear por él", "Empujar al otro", "Irse enfadados", "El juego cooperativo y turnarse asegura diversión para ambos.", 1),
                    ("¿Cómo saludas a tu maestra por la mañana al llegar?", "Buenos días", "Hola tú", "Dame eso", "Adiós", "Saludar cordialmente demuestra educación y aprecio.", 1),
                    ("Si juegas un juego y pierdes, ¿qué actitud es la correcta?", "Felicitar al ganador y seguir divirtiéndose", "Llorar y tirar el tablero", "Decir que el otro hizo trampa", "No volver a hablarle", "Saber perder es clave para mantener amistades y disfrutar del juego.", 1),
                    ("Si entras a un lugar donde hay personas conversando, ¿qué haces?", "Saludar con respeto sin interrumpir", "Gritar fuerte", "Ignorar a todos", "Correr", "Ingresar con educación implica saludar de acuerdo al contexto.", 1),
                    ("Si lastimas a alguien sin querer, ¿qué debes hacer?", "Pedir disculpas sinceras", "Culpar a otro", "Esconderte", "Reírte", "Pedir perdón muestra responsabilidad y repara el daño social.", 1),
                    ("Cuando alguien te está hablando en clase, tú debes:", "Escuchar con atención", "Mirar al techo", "Hablar al mismo tiempo", "Gritar", "La escucha activa es la habilidad social más importante.", 1),
                    ("¿Por qué es importante trabajar en equipo?", "Porque combinamos talentos para lograr metas comunes", "Para trabajar menos", "Para mandar a los demás", "Para discutir", "La sinergia del equipo permite resolver problemas más complejos.", 2),
                    ("¿Qué significa tener asertividad?", "Expresar lo que piensas y sientes con respeto", "Quedarse callado siempre", "Gritar para imponer tu idea", "Enojarse si no te escuchan", "La asertividad comunica con claridad y respeto por uno y el otro.", 2),
                    ("Si ves que un grupo excluye a un niño nuevo, ¿qué haces?", "Lo invitas a integrarse con ustedes", "Te unes a la exclusión", "Lo ignoras por completo", "Te burlas de él", "Incluir a otros muestra liderazgo positivo y empatía.", 2),
                    ("¿Cómo podemos resolver un desacuerdo sin llegar a pelear?", "Hablando con calma y buscando acuerdos", "Gritando más fuerte", "Ignorando el problema", "Haciendo un pulso de fuerza", "La negociación y el diálogo pacífico son las mejores soluciones.", 2),
                    ("Si un amigo te cuenta un secreto personal, tú debes:", "Guardar su confianza y no contarlo", "Publicarlo en redes", "Contárselo a todos", "Burlarte de él", "La lealtad y la discreción sostienen las relaciones de amistad.", 2),
                    ("Tener buenos modales en la mesa significa:", "Masticar con la boca cerrada y usar servilleta", "Hablar con la boca llena", "Jugar con la comida", "Gritar pidiendo más", "Los modales demuestran respeto por quienes comparten la mesa.", 2),
                    ("Si prometes ayudar a un amigo con su tarea, ¿qué debes hacer?", "Cumplir tu promesa", "Olvidarlo y jugar", "Cobrarle dinero", "Decirle que no puedes al final", "Cumplir los compromisos genera confianza y seguridad social.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idSoc}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 17. Empatía
            if (conceptMap.TryGetValue("Empatía", out int idEmp))
            {
                var preguntas = new[]
                {
                    ("¿Qué es la empatía?", "Ponerse en el lugar del otro para entenderlo", "Ganar todas las carreras", "Ser el más inteligente de la clase", "Comprar muchos regalos", "La empatía es la capacidad de sintonizar con el sentir ajeno.", 1),
                    ("Si ves a un niño llorar porque se cayó, ¿cómo demuestras empatía?", "Acercándote a ver si está bien y consolarlo", "Corriendo y riéndote", "Ignorándolo y pasando de largo", "Señalándolo con el dedo", "Demostrar preocupación valida su dolor y lo hace sentir apoyado.", 1),
                    ("Si tu amigo está triste porque su mascota se enfermó, tú:", "Lo acompañas y le dices que lo sientes", "Le dices que no es para tanto", "Le hablas de tus juguetes nuevos", "Te burlas de su tristeza", "Acompañar en el dolor es una muestra genuina de empatía.", 1),
                    ("¿Cómo te sentirías si nadie quisiera jugar contigo en el recreo?", "Triste y rechazado", "Feliz y aliviado", "Enojado con ganas de golpear", "Sorprendido", "La exclusión social genera dolor emocional y tristeza.", 1),
                    ("Si un compañero nuevo no habla bien tu idioma, ¿qué haces?", "Le hablas despacio y lo ayudas a entender", "Te burlas de su acento", "Lo ignoras por completo", "Le dices que no hable", "Facilitar la comunicación integra y demuestra gran empatía.", 1),
                    ("Si tu mamá llega muy cansada del trabajo, una acción empática es:", "Ayudar a ordenar tus juguetes sin que te lo pida", "Pedirle que te cocine ya", "Hacer mucho ruido", "Quejarte por todo", "Colaborar en el hogar alivia la carga de quien está cansado.", 1),
                    ("La empatía nos ayuda a:", "Tener mejores relaciones y evitar conflictos", "Ganar más dinero", "Ser más fuertes físicamente", "Mandarle a los demás", "Comprender a los demás fomenta la paz y la cooperación social.", 1),
                    ("Si un amigo te cuenta que tiene miedo a la oscuridad, ¿qué le dices?", "Entiendo tu miedo, a mí también me pasa a veces", "Eso es de bebés", "No seas cobarde", "Qué risa me da", "Validar el miedo de los demás los ayuda a superarlo sin vergüenza.", 1),
                    ("¿Por qué es importante considerar los sentimientos de otros antes de bromear?", "Porque una broma puede herir a alguien aunque no sea la intención", "Para ser el más gracioso", "No es importante", "Para que todos se rían de él", "El límite del humor es el respeto y el bienestar del otro.", 2),
                    ("Si ves que a tu profesora se le caen los exámenes al suelo, ¿qué haces?", "Le ayudas a recogerlos rápidamente", "Te ríes con tus compañeros", "Te quedas sentado mirando", "Sales del salón corriendo", "Colaborar espontáneamente demuestra respeto y civismo.", 2),
                    ("La empatía cognitiva consiste en:", "Comprender el punto de vista del otro mentalmente", "Sentir el mismo dolor físico", "Darle regalos a todos", "Pensar solo en uno mismo", "Es entender la perspectiva del otro a nivel intelectual.", 2),
                    ("La empatía emocional consiste en:", "Conectarse con los sentimientos y sentir compasión", "Enojarse al mismo tiempo", "Llorar por cualquier cosa", "No tener control de las emociones", "Es sentir resonancia afectiva ante la emoción del prójimo.", 2),
                    ("Si un amigo está muy feliz por haber aprendido a andar en bici, tú:", "Te alegras genuinamente por su logro", "Le dices que tú ya sabías desde hace mucho", "Le cambias el tema de conversación", "Sientes envidia y te enojas", "Alegrarse por el éxito ajeno es una forma madura de empatía.", 2),
                    ("Si tu hermano está estudiando y hay mucho ruido en casa, ¿qué haces?", "Bajas el volumen de la tele o juegas en silencio", "Haces más ruido todavía", "Le dices que estudie en otra parte", "Te quejas con tus papás", "Respetar el espacio y concentración de otros muestra consideración.", 2),
                    ("Una persona empática se caracteriza por:", "Saber escuchar activamente sin juzgar", "Hablar siempre de sí misma", "Interrumpir a los demás", "Dar órdenes constantemente", "Escuchar con atención e interés es la vía principal de la empatía.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idEmp}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 18. Motricidad fina
            if (conceptMap.TryGetValue("Motricidad fina", out int idMotor))
            {
                var preguntas = new[]
                {
                    ("¿Qué herramienta usas para recortar papel siguiendo una línea?", "Las tijeras", "El pincel", "El martillo", "La regla", "Las tijeras infantiles permiten entrenar la precisión de los dedos.", 1),
                    ("¿Qué actividad ayuda a fortalecer los músculos de los dedos?", "Moldear plastilina", "Correr en el patio", "Ver televisión", "Dormir una siesta", "Moldear plastilina ejercita la fuerza y destreza de las manos.", 1),
                    ("Para ensartar cuentas en un hilo y hacer un collar necesitas:", "Coordinación de tus dedos", "Fuerza en las piernas", "Saber leer rápido", "Tener ojos azules", "Enhebrar requiere precisión milimétrica y pinza digital.", 1),
                    ("¿Cómo se llama la posición de los dedos para agarrar un lápiz?", "Pinza digital (pulgar e índice)", "Puño cerrado", "Manos abiertas", "Dedos cruzados", "La pinza permite un trazo controlado y cómodo al escribir.", 1),
                    ("¿Qué objeto usas para pegar recortes de papel en tu cuaderno?", "Pegamento en barra", "Lápiz de color", "Tijeras", "Borrador", "El pegamento fija las hojas de papel de forma limpia.", 1),
                    ("Hacer bolitas de papel con los dedos es un ejercicio de:", "Motricidad fina", "Fuerza de piernas", "Velocidad de carrera", "Equilibrio corporal", "Rasgar y hacer bolitas activa los músculos pequeños de la mano.", 1),
                    ("Para pintar con precisión dentro de un dibujo sin salirte usas:", "Movimientos cortos y controlados", "Pintar muy rápido con todo el brazo", "Cerrar los ojos", "Usar el pie derecho", "El control del trazo fino evita salirse de los límites visuales.", 1),
                    ("¿Qué utensilio usas para abrochar los botones de tu camisa?", "Los dedos pulgar e índice", "Toda la palma", "Los dientes", "Una regla", "Abrochar botones es una destreza diaria de motricidad fina.", 1),
                    ("¿Por qué es importante practicar el trazado de líneas y curvas?", "Nos prepara para escribir letras y números", "Para ser más altos", "No tiene importancia", "Para correr más rápido", "El trazado entrena el control motor necesario para la escritura.", 2),
                    ("Para armar un rompecabezas de piezas pequeñas necesitas:", "Paciencia y coordinación ojo-mano", "Fuerza en los brazos", "Correr a gran velocidad", "Gritar fuerte", "Encajar piezas requiere observación y precisión fina.", 2),
                    ("El origami (arte de doblar papel) ejercita principalmente:", "La precisión manual y concentración", "La fuerza muscular de la espalda", "El oído musical", "La resistencia física", "Doblar papel con exactitud requiere un gran control digital.", 2),
                    ("Para abrocharse los cordones de los zapatos de forma correcta:", "Se requiere práctica de coordinación bimanual", "No hace falta usar las manos", "Se usan los pies", "Se hace con los ojos cerrados", "Atar cordones es una de las tareas finas coordinadas más complejas.", 2),
                    ("El uso del teclado y ratón de la computadora requiere:", "Coordinación visomotora fina", "Fuerza bruta", "Dar saltos", "Cantar", "Hacer clic y teclear ejercitan la destreza digital y visual.", 2),
                    ("Para tejer o coser con aguja e hilo se necesita:", "Una excelente precisión y motricidad fina", "Mucha velocidad de piernas", "Saber nadar", "Hacer fuerza con los hombros", "Enhebrar y pasar la aguja son acciones de altísima precisión manual.", 2),
                    ("Pintar con un pincel delgado sobre un lienzo ejercita:", "El control fino del pulso", "La fuerza de los pies", "La capacidad de salto", "El equilibrio sobre un pie", "El pincel fino exige regular la presión de los dedos sobre el mango.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idMotor}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            // 19. Creatividad
            if (conceptMap.TryGetValue("Creatividad", out int idCreat))
            {
                var preguntas = new[]
                {
                    ("¿Qué color se forma al mezclar azul y amarillo?", "Verde", "Morado", "Naranja", "Gris", "La mezcla creativa de azul y amarillo genera el verde.", 1),
                    ("¿Con qué material moldeable podemos crear figuras de animales?", "Plastilina o arcilla", "Papel de periódico seco", "Agua corriente", "Piedras grandes", "La plastilina es blanda y permite moldear cualquier forma.", 1),
                    ("Si dibujas un sol con lentes de sol y sonriendo, estás usando:", "Tu imaginación y creatividad", "Una regla matemática", "Un libro de historia", "Un termómetro", "Darle vida y personalidad a objetos inanimados es muy creativo.", 1),
                    ("Una forma muy creativa de contar una historia inventada es:", "Escribir un cuento o hacer una obra", "Copiar un libro de texto", "Quedarse callado", "Dormir", "Crear narrativas entrena el pensamiento lingüístico y creativo.", 1),
                    ("¿Qué actividad artística usa acuarelas y pinceles?", "Pintura", "Canto", "Danza", "Escultura", "Pintar con acuarelas permite mezclar colores y texturas.", 1),
                    ("Si inventas un juego nuevo con tus propias reglas en el recreo, eres:", "Creativo", "Aburrido", "Egoísta", "Lento", "Crear nuevas formas de diversión requiere ingenio e iniciativa.", 1),
                    ("¿Qué objeto se usa para dar color a tus dibujos sobre papel?", "Lápices de colores o crayones", "Pegamento líquido", "Tijeras de punta roma", "Borrador de goma", "Los crayones y lápices pigmentan el papel dando vida al dibujo.", 1),
                    ("Cantar una canción inventada por ti es una actividad:", "Creativa y musical", "Deportiva", "Científica", "De matemáticas", "Inventar melodías y letras activa la creatividad sonora.", 1),
                    ("¿Qué es el pensamiento lateral o creativo?", "Buscar soluciones originales a un problema", "Seguir siempre el mismo camino", "Enojarse si algo no sale", "Copiar la respuesta de otro", "El pensamiento lateral busca respuestas innovadoras e inusuales.", 2),
                    ("Para hacer un collage muy vistoso en clase, puedes usar:", "Diversos materiales y texturas recortadas", "Solo una hoja blanca limpia", "Un lápiz negro nada más", "Agua limpia", "Combinar telas, papeles y texturas potencia la composición visual.", 2),
                    ("La creatividad nos ayuda en la vida diaria a:", "Resolver problemas de formas novedosas", "Hacer las cosas siempre igual", "Aburrirnos rápido", "No pensar en nada", "La adaptabilidad creativa nos permite superar obstáculos cotidianos.", 2),
                    ("¿Qué es una metáfora en un poema creativo?", "Comparar dos cosas que se parecen de forma bella", "Una operación matemática", "Una regla de ortografía", "Una palabra inventada", "La metáfora asocia conceptos creativamente (ej: cabellos de oro).", 2),
                    ("Al inventar un baile o coreografía con música, usas la creatividad:", "Corporal y rítmica", "Escrita", "Matemática", "Científica", "Expresar ideas y ritmos con el cuerpo es una disciplina artística.", 2),
                    ("Diseñar y construir un cohete de cartón con cajas recicladas es:", "Una gran muestra de ingenio y reciclaje creativo", "Un juguete de metal comprado", "Algo inservible", "Una tarea aburrida", "Dar nueva vida a materiales desechados estimula el diseño.", 2),
                    ("Los inventores utilizan la creatividad para:", "Crear nuevos aparatos que ayudan a la humanidad", "Copiar inventos antiguos", "Hacer las cosas más difíciles", "Destruir objetos", "El proceso de invención requiere imaginar soluciones inexistentes.", 2)
                };
                foreach (var (txt, cor, b, c, d, exp, niv) in preguntas)
                    cmds.Add($"INSERT INTO PreguntaEducativa VALUES ({idCreat}, N'{txt.Replace("'", "''")}', N'{cor.Replace("'", "''")}', N'{b.Replace("'", "''")}', N'{c.Replace("'", "''")}', N'{d.Replace("'", "''")}', N'{exp.Replace("'", "''")}', {niv}, 1)");
            }

            foreach (var query in cmds)
            {
                using (var cmd = new SqlCommand(query, conn))
                {
                    await cmd.ExecuteNonQueryAsync();
                }
            }
        }

        public static async Task<List<PreguntaEducativa>> GetPreguntasPorConceptoAsync(int idUsuario, List<int> idConceptos, int limit = 5)
        {
            var list = new List<PreguntaEducativa>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                if (idConceptos == null || idConceptos.Count == 0) return list;
                string inList = string.Join(",", idConceptos);
                
                var sql = $@"
                    SELECT id_pregunta, id_concepto, texto, opcion_correcta, opcion_b, opcion_c, opcion_d, explicacion, nivel
                    FROM PreguntaEducativa p
                    WHERE p.activo = 1
                      AND p.id_concepto IN ({inList})
                      AND NOT EXISTS (
                          SELECT 1 FROM PreguntaVista pv
                          WHERE pv.id_pregunta = p.id_pregunta
                            AND pv.id_usuario = @u
                            AND pv.fecha_vista > DATEADD(DAY, -14, GETDATE())
                      )";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                {
                    list.Add(new PreguntaEducativa
                    {
                        IdPregunta = r.GetInt32(0),
                        IdConcepto = r.GetInt32(1),
                        Texto = r.GetString(2),
                        OpcionCorrecta = r.GetString(3),
                        OpcionB = r.GetString(4),
                        OpcionC = r.GetString(5),
                        OpcionD = r.GetString(6),
                        Explicacion = r.IsDBNull(7) ? null : r.GetString(7),
                        Nivel = r.GetInt32(8)
                    });
                }
            }
            catch { }
            return list;
        }

        public static async Task<List<int>> GetConceptosPorActividadAsync(int idActividad)
        {
            var list = new List<int>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var cmd = new SqlCommand("SELECT id_concepto FROM ActividadConcepto WHERE id_actividad = @ia", conn);
                cmd.Parameters.AddWithValue("@ia", idActividad);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    list.Add(r.GetInt32(0));
            }
            catch { }
            return list;
        }

        public static async Task MarcarPreguntaVistaAsync(int idUsuario, int idPregunta)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                var sql = @"
                    IF NOT EXISTS (SELECT 1 FROM PreguntaVista WHERE id_usuario = @u AND id_pregunta = @p)
                        INSERT INTO PreguntaVista (id_usuario, id_pregunta, fecha_vista) VALUES (@u, @p, GETDATE())
                    ELSE
                        UPDATE PreguntaVista SET fecha_vista = GETDATE() WHERE id_usuario = @u AND id_pregunta = @p";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                cmd.Parameters.AddWithValue("@p", idPregunta);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        public static async Task LimpiarPreguntasViejasAsync()
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                // Limpiamos preguntas vistas hace más de 14 días para la ventana anti-repetición
                var cmd = new SqlCommand("DELETE FROM PreguntaVista WHERE fecha_vista < DATEADD(DAY, -14, GETDATE())", conn);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        // ============================================================
        //   EVALUACIÓN DIAGNÓSTICA (Prioridad 6)
        // ============================================================

        public static async Task<bool> NecesitaDiagnosticoAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);
                var cmd = new SqlCommand("SELECT completado FROM DiagnosticoInicial WHERE id_usuario = @u", conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                var res = await cmd.ExecuteScalarAsync();
                if (res == null || res == DBNull.Value) return true;
                return !Convert.ToBoolean(res);
            }
            catch { return false; }
        }

        public static async Task MarcarDiagnosticoCompletadoAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);
                var sql = @"
                    IF EXISTS (SELECT 1 FROM DiagnosticoInicial WHERE id_usuario = @u)
                        UPDATE DiagnosticoInicial SET completado = 1, fecha_completado = GETDATE() WHERE id_usuario = @u
                    ELSE
                        INSERT INTO DiagnosticoInicial (id_usuario, completado, fecha_completado) VALUES (@u, 1, GETDATE())";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                await cmd.ExecuteNonQueryAsync();
            }
            catch { }
        }

        public static async Task AjustarBKTSegunDiagnosticoAsync(int idUsuario, Dictionary<string, bool> resultadosArea)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);
                foreach (var kv in resultadosArea)
                {
                    string areaNombre = kv.Key;
                    bool correcto = kv.Value;
                    double initialBkt = correcto ? 0.50 : 0.10;
                    
                    var cmd = new SqlCommand(@"
                        SELECT c.id_concepto
                        FROM ConceptoEducativo c
                        JOIN AreaAprendizaje a ON a.id_area = c.id_area
                        WHERE a.nombre LIKE @a", conn);
                    cmd.Parameters.AddWithValue("@a", "%" + areaNombre + "%");
                    
                    var concepts = new List<int>();
                    using (var r = await cmd.ExecuteReaderAsync())
                    {
                        while (await r.ReadAsync()) concepts.Add(r.GetInt32(0));
                    }
                    
                    foreach (var cid in concepts)
                    {
                        var upsert = @"
                            IF EXISTS (SELECT 1 FROM MasteryConcepto WHERE id_usuario = @u AND id_concepto = @c)
                                UPDATE MasteryConcepto SET p_mastery = @p, intentos = 1, ultima_actualizacion = GETDATE() WHERE id_usuario = @u AND id_concepto = @c
                            ELSE
                                INSERT INTO MasteryConcepto (id_usuario, id_concepto, p_mastery, intentos, ultima_actualizacion) VALUES (@u, @c, @p, 1, GETDATE())";
                        var ucmd = new SqlCommand(upsert, conn);
                        ucmd.Parameters.AddWithValue("@u", idUsuario);
                        ucmd.Parameters.AddWithValue("@c", cid);
                        ucmd.Parameters.AddWithValue("@p", initialBkt);
                        await ucmd.ExecuteNonQueryAsync();
                    }
                }
            }
            catch { }
        }

        // ============================================================
        //   ADAPTABILIDAD DEL CAMINO DIARIO (Prioridad 2)
        // ============================================================

        public static async Task<List<int>> GetIdAreasConceptosDebilesAsync(int idUsuario)
        {
            var list = new List<int>();
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                await EnsureBktTablasAsync(conn);
                var sql = @"
                    SELECT DISTINCT c.id_area
                    FROM MasteryConcepto m
                    JOIN ConceptoEducativo c ON c.id_concepto = m.id_concepto
                    WHERE m.id_usuario = @u AND m.p_mastery < 0.45";
                var cmd = new SqlCommand(sql, conn);
                cmd.Parameters.AddWithValue("@u", idUsuario);
                using var r = await cmd.ExecuteReaderAsync();
                while (await r.ReadAsync())
                    list.Add(r.GetInt32(0));
            }
            catch { }
            return list;
        }

        // ============================================================
        //   REPORTE DE PADRES (Prioridad 8)
        // ============================================================

        public static async Task<ReporteEstudianteData?> GetDatosReporteAsync(int idUsuario)
        {
            try
            {
                await using var conn = GetConnection();
                await conn.OpenAsync();
                
                var stdCmd = new SqlCommand("SELECT nombre + ' ' + apellido, grado_escolar FROM Usuario WHERE id_usuario = @u", conn);
                stdCmd.Parameters.AddWithValue("@u", idUsuario);
                string studentName = "";
                int? grado = null;
                using (var r = await stdCmd.ExecuteReaderAsync())
                {
                    if (await r.ReadAsync())
                    {
                        studentName = r.GetString(0);
                        grado = r.IsDBNull(1) ? null : r.GetInt32(1);
                    }
                    else
                    {
                        return null;
                    }
                }
                
                var streakCmd = new SqlCommand("SELECT racha_dias FROM PerfilEstudiante WHERE id_usuario = @u", conn);
                streakCmd.Parameters.AddWithValue("@u", idUsuario);
                int streak = Convert.ToInt32(await streakCmd.ExecuteScalarAsync() ?? 0);
                
                var actCmd = new SqlCommand(@"
                    SELECT COUNT(*), ISNULL(AVG(CAST(puntaje AS FLOAT)), 0), ISNULL(SUM(xp_ganado), 0)
                    FROM HistorialActividad
                    WHERE id_usuario = @u AND completada = 1 AND fecha_realizada >= DATEADD(day, -7, GETDATE())", conn);
                actCmd.Parameters.AddWithValue("@u", idUsuario);
                int completed = 0;
                double avgScore = 0;
                int xpGanado = 0;
                using (var r = await actCmd.ExecuteReaderAsync())
                {
                    if (await r.ReadAsync())
                    {
                        completed = r.GetInt32(0);
                        avgScore = r.GetDouble(1);
                        xpGanado = r.GetInt32(2);
                    }
                }
                
                var topAreasCmd = new SqlCommand(@"
                    SELECT TOP 3 a.nombre
                    FROM XpPorArea x
                    JOIN AreaAprendizaje a ON a.id_area = x.id_area
                    WHERE x.id_usuario = @u
                    ORDER BY x.experiencia DESC", conn);
                topAreasCmd.Parameters.AddWithValue("@u", idUsuario);
                var topAreasList = new List<string>();
                using (var r = await topAreasCmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync()) topAreasList.Add(r.GetString(0));
                }
                string topAreas = string.Join(", ", topAreasList);
                if (string.IsNullOrEmpty(topAreas)) topAreas = "Ninguna registrada";
                
                var weakCmd = new SqlCommand(@"
                    SELECT TOP 4 c.nombre
                    FROM MasteryConcepto m
                    JOIN ConceptoEducativo c ON c.id_concepto = m.id_concepto
                    WHERE m.id_usuario = @u AND m.p_mastery < 0.5
                    ORDER BY m.p_mastery ASC", conn);
                weakCmd.Parameters.AddWithValue("@u", idUsuario);
                var weakList = new List<string>();
                using (var r = await weakCmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync()) weakList.Add(r.GetString(0));
                }
                string weak = string.Join(", ", weakList);
                if (string.IsNullOrEmpty(weak)) weak = "Ninguno registrado";
                
                var strongCmd = new SqlCommand(@"
                    SELECT TOP 4 c.nombre
                    FROM MasteryConcepto m
                    JOIN ConceptoEducativo c ON c.id_concepto = m.id_concepto
                    WHERE m.id_usuario = @u AND m.p_mastery >= 0.75
                    ORDER BY m.p_mastery DESC", conn);
                strongCmd.Parameters.AddWithValue("@u", idUsuario);
                var strongList = new List<string>();
                using (var r = await strongCmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync()) strongList.Add(r.GetString(0));
                }
                string strong = string.Join(", ", strongList);
                if (string.IsNullOrEmpty(strong)) strong = "Ninguno registrado";
                
                var dailyCmd = new SqlCommand(@"
                    SELECT CAST(fecha_realizada AS DATE), COUNT(*)
                    FROM HistorialActividad
                    WHERE id_usuario = @u AND completada = 1 AND fecha_realizada >= DATEADD(day, -7, GETDATE())
                    GROUP BY CAST(fecha_realizada AS DATE)
                    ORDER BY CAST(fecha_realizada AS DATE)", conn);
                dailyCmd.Parameters.AddWithValue("@u", idUsuario);
                var dailyDict = new Dictionary<string, int>();
                using (var r = await dailyCmd.ExecuteReaderAsync())
                {
                    while (await r.ReadAsync())
                    {
                        dailyDict[r.GetDateTime(0).ToString("yyyy-MM-dd")] = r.GetInt32(1);
                    }
                }
                
                var dailyList = new List<string>();
                for (int i = 6; i >= 0; i--)
                {
                    var dateStr = DateTime.Today.AddDays(-i).ToString("yyyy-MM-dd");
                    int cnt = dailyDict.TryGetValue(dateStr, out int val) ? val : 0;
                    dailyList.Add($"{{\"fecha\":\"{dateStr}\",\"cantidad\":{cnt}}}");
                }
                string dailyJson = "[" + string.Join(",", dailyList) + "]";
                
                return new ReporteEstudianteData
                {
                    NombreEstudiante = studentName,
                    GradoEscolar = grado,
                    ActividadesCompletadas = completed,
                    PromedioPuntaje = avgScore,
                    XpGanado = xpGanado,
                    RachaActual = streak,
                    TopAreas = topAreas,
                    ConceptosDebiles = weak,
                    ConceptosDominados = strong,
                    ActividadPorDiaJson = dailyJson
                };
            }
            catch { return null; }
        }
    }
}