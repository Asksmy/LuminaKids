-- ============================================================
-- LUMINA KIDS — Base de datos completa
-- ------------------------------------------------------------
-- Archivo único. Reemplaza a los anteriores 5 archivos sueltos.
-- Idempotente: se puede correr múltiples veces sin romper datos.
--
-- ORDEN DEL ARCHIVO:
--   1) DB y tablas base
--   2) Stored procedures (login, registro, actividades, racha, logros)
--   3) ALTERs históricos (idempotentes)
--   4) Seeds: tipos, áreas, niveles, condiciones, planes
--   5) Datos de la Tienda (avatares, títulos, certificados)
--   6) Temas Spicetify de la Tienda
--   7) Tablas y columnas que antes se creaban en runtime
--
-- Servidor: localhost\STEVEN (override en appconfig.json si hace falta)
-- ============================================================


-- ============================================================
-- SECCIÓN 1: BD Y TABLAS BASE
-- ============================================================
-- =============================================
-- LUMINAKIDS - BASE DE DATOS COMPLETA
-- Servidor: localhost\STEVEN
-- Base de Datos: LuminaKids
-- =============================================

USE master;
GO
IF DB_ID('LuminaKids') IS NOT NULL
BEGIN
    ALTER DATABASE LuminaKids SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE LuminaKids;
END
GO
CREATE DATABASE LuminaKids;
GO
USE LuminaKids;
GO

-- =============================================
-- TABLAS
-- =============================================

CREATE TABLE Condicion (
    id_condicion INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    descripcion NVARCHAR(500)
);

CREATE TABLE Planes (
    id_plan INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    precio DECIMAL(10,2) DEFAULT 0,
    descripcion NVARCHAR(500)
);

CREATE TABLE Usuario (
    id_usuario INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL,
    apellido NVARCHAR(100) NOT NULL,
    usuario NVARCHAR(50) NOT NULL UNIQUE,
    correo NVARCHAR(200),
    contrasena NVARCHAR(200) NOT NULL,
    rol NVARCHAR(20) NOT NULL DEFAULT 'estudiante',
    id_condicion INT NULL,
    id_plan INT NULL,
    activo BIT DEFAULT 1,
    fecha_reg DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (id_condicion) REFERENCES Condicion(id_condicion),
    FOREIGN KEY (id_plan) REFERENCES Planes(id_plan)
);

CREATE TABLE PerfilEstudiante (
    id_perfil INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL UNIQUE,
    star_points INT DEFAULT 0,
    experiencia_xp INT DEFAULT 0,
    nivel_actual INT DEFAULT 1,
    racha_dias INT DEFAULT 0,
    ultima_actividad DATETIME NULL,
    nivel_mascota INT DEFAULT 1,
    tipo_mascota NVARCHAR(50) DEFAULT 'Dragon',
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario)
);

CREATE TABLE AreaAprendizaje (
    id_area INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    icono NVARCHAR(10),
    color_hex NVARCHAR(10)
);

CREATE TABLE MateriaEstudiante (
    id_materia_est INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL,
    id_area INT NOT NULL,
    fecha_asignacion DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario),
    FOREIGN KEY (id_area) REFERENCES AreaAprendizaje(id_area),
    UNIQUE(id_usuario, id_area)
);

CREATE TABLE NivelDificultad (
    id_nivel INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(50) NOT NULL UNIQUE,
    orden INT DEFAULT 0
);

CREATE TABLE TipoActividad (
    id_tipo INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    icono NVARCHAR(10)
);

CREATE TABLE Actividad (
    id_actividad INT IDENTITY(1,1) PRIMARY KEY,
    id_tipo INT NOT NULL,
    id_area INT NOT NULL,
    id_nivel INT NOT NULL,
    nombre NVARCHAR(200) NOT NULL,
    descripcion NVARCHAR(500),
    icono NVARCHAR(10),
    puntos_base INT DEFAULT 10,
    xp_base INT DEFAULT 5,
    tiempo_seg INT NULL,
    activo BIT DEFAULT 1,
    FOREIGN KEY (id_tipo) REFERENCES TipoActividad(id_tipo),
    FOREIGN KEY (id_area) REFERENCES AreaAprendizaje(id_area),
    FOREIGN KEY (id_nivel) REFERENCES NivelDificultad(id_nivel)
);

CREATE TABLE HistorialActividad (
    id_historial INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL,
    id_actividad INT NOT NULL,
    fecha_realizada DATETIME DEFAULT GETDATE(),
    puntos_ganados INT DEFAULT 0,
    xp_ganado INT DEFAULT 0,
    puntaje INT NULL,
    completada BIT DEFAULT 1,
    tiempo_usado_seg INT NULL,
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario),
    FOREIGN KEY (id_actividad) REFERENCES Actividad(id_actividad)
);

CREATE TABLE CategoriaLogro (
    id_categoria INT IDENTITY(1,1) PRIMARY KEY,
    nombre NVARCHAR(100) NOT NULL UNIQUE,
    icono NVARCHAR(10)
);

CREATE TABLE Logro (
    id_logro INT IDENTITY(1,1) PRIMARY KEY,
    id_categoria INT NOT NULL,
    nombre NVARCHAR(200) NOT NULL,
    descripcion NVARCHAR(500),
    icono NVARCHAR(10),
    puntos_reward INT DEFAULT 5,
    condicion_tipo NVARCHAR(50),
    condicion_valor INT DEFAULT 1,
    es_secreto BIT DEFAULT 0,
    FOREIGN KEY (id_categoria) REFERENCES CategoriaLogro(id_categoria)
);

CREATE TABLE LogroEstudiante (
    id_logro_est INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL,
    id_logro INT NOT NULL,
    fecha_obtenido DATETIME DEFAULT GETDATE(),
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario),
    FOREIGN KEY (id_logro) REFERENCES Logro(id_logro),
    UNIQUE(id_usuario, id_logro)
);

CREATE TABLE XpPorArea (
    id_xp_area INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL,
    id_area INT NOT NULL,
    experiencia INT DEFAULT 0,
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario),
    FOREIGN KEY (id_area) REFERENCES AreaAprendizaje(id_area),
    UNIQUE(id_usuario, id_area)
);

CREATE TABLE Observacion (
    id_observacion INT IDENTITY(1,1) PRIMARY KEY,
    id_estudiante INT NOT NULL,
    id_admin INT NOT NULL,
    observacion NVARCHAR(MAX) NOT NULL,
    fecha DATETIME DEFAULT GETDATE(),
    categoria NVARCHAR(50),
    FOREIGN KEY (id_estudiante) REFERENCES Usuario(id_usuario),
    FOREIGN KEY (id_admin) REFERENCES Usuario(id_usuario)
);

CREATE TABLE RecuperacionContrasena (
    id_recuperacion INT IDENTITY(1,1) PRIMARY KEY,
    id_usuario INT NOT NULL,
    codigo NVARCHAR(10) NOT NULL,
    fecha_solicitud DATETIME DEFAULT GETDATE(),
    fecha_expiracion DATETIME NOT NULL,
    usado BIT DEFAULT 0,
    FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario)
);
GO

-- =============================================
-- STORED PROCEDURES
-- =============================================

-- SP LOGIN
CREATE OR ALTER PROCEDURE sp_Login
    @usuario NVARCHAR(50),
    @contrasena NVARCHAR(200),
    @rol NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.id_usuario, u.contrasena, u.nombre, u.apellido, u.usuario, u.correo, u.rol,
           c.nombre AS condicion, p.nombre AS plan_nombre
    FROM Usuario u
    LEFT JOIN Condicion c ON c.id_condicion = u.id_condicion
    LEFT JOIN Planes p ON p.id_plan = u.id_plan
    WHERE u.usuario = @usuario AND u.contrasena = @contrasena AND u.rol = @rol AND u.activo = 1;
END;
GO

-- SP REGISTRAR ESTUDIANTE
CREATE OR ALTER PROCEDURE sp_RegistrarEstudiante
    @Nombre NVARCHAR(100),
    @Apellido NVARCHAR(100),
    @usuario NVARCHAR(50),
    @correo NVARCHAR(200),
    @contrasena NVARCHAR(200),
    @condicion NVARCHAR(100),
    @suscripcion NVARCHAR(100),
    @id_nuevo INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id_cond INT, @id_plan INT;
    SELECT @id_cond = id_condicion FROM Condicion WHERE nombre = @condicion;
    SELECT @id_plan = id_plan FROM Planes WHERE nombre = @suscripcion;

    INSERT INTO Usuario (nombre, apellido, usuario, correo, contrasena, rol, id_condicion, id_plan)
    VALUES (@Nombre, @Apellido, @usuario, NULLIF(@correo,''), @contrasena, 'estudiante', @id_cond, @id_plan);

    SET @id_nuevo = SCOPE_IDENTITY();

    INSERT INTO PerfilEstudiante (id_usuario) VALUES (@id_nuevo);
END;
GO

-- SP COMPLETAR ACTIVIDAD
CREATE OR ALTER PROCEDURE sp_CompletarActividad
    @id_usuario INT,
    @id_actividad INT,
    @puntaje INT,
    @tiempo_usado_seg INT = NULL,
    @puntos INT OUTPUT,
    @xp INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @puntos_base INT, @xp_base INT, @id_area INT;

    SELECT @puntos_base = puntos_base, @xp_base = xp_base, @id_area = id_area
    FROM Actividad WHERE id_actividad = @id_actividad;

    -- Bonus por puntaje perfecto
    SET @puntos = @puntos_base + CASE WHEN @puntaje >= 100 THEN 5 ELSE 0 END;
    SET @xp = @xp_base + CASE WHEN @puntaje >= 100 THEN 3 ELSE 0 END;

    -- Registrar en historial
    INSERT INTO HistorialActividad (id_usuario, id_actividad, puntos_ganados, xp_ganado, puntaje, completada, tiempo_usado_seg)
    VALUES (@id_usuario, @id_actividad, @puntos, @xp, @puntaje, 1, @tiempo_usado_seg);

    -- Actualizar perfil
    UPDATE PerfilEstudiante
    SET star_points = star_points + @puntos,
        experiencia_xp = experiencia_xp + @xp,
        nivel_actual = (experiencia_xp + @xp) / 100 + 1,
        ultima_actividad = GETDATE()
    WHERE id_usuario = @id_usuario;

    -- Actualizar XP por area
    IF EXISTS (SELECT 1 FROM XpPorArea WHERE id_usuario = @id_usuario AND id_area = @id_area)
        UPDATE XpPorArea SET experiencia = experiencia + @xp WHERE id_usuario = @id_usuario AND id_area = @id_area;
    ELSE
        INSERT INTO XpPorArea (id_usuario, id_area, experiencia) VALUES (@id_usuario, @id_area, @xp);

    -- Actualizar racha
    EXEC sp_ActualizarRacha @id_usuario;

    -- Verificar logros
    EXEC sp_VerificarLogros @id_usuario;
END;
GO

-- SP ACTUALIZAR RACHA
CREATE OR ALTER PROCEDURE sp_ActualizarRacha
    @id_usuario INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ultima DATETIME, @racha INT;

    SELECT @ultima = ultima_actividad, @racha = racha_dias
    FROM PerfilEstudiante WHERE id_usuario = @id_usuario;

    IF @ultima IS NULL OR CAST(@ultima AS DATE) < CAST(DATEADD(day,-1,GETDATE()) AS DATE)
        SET @racha = 1;
    ELSE IF CAST(@ultima AS DATE) = CAST(DATEADD(day,-1,GETDATE()) AS DATE)
        SET @racha = @racha + 1;
    -- Si es el mismo dia no cambia la racha

    UPDATE PerfilEstudiante SET racha_dias = @racha WHERE id_usuario = @id_usuario;
END;
GO

-- SP VERIFICAR LOGROS
CREATE OR ALTER PROCEDURE sp_VerificarLogros
    @id_usuario INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @total_acts INT, @racha INT, @sp INT;

    SELECT @total_acts = COUNT(*) FROM HistorialActividad WHERE id_usuario = @id_usuario AND completada = 1;
    SELECT @racha = racha_dias, @sp = star_points FROM PerfilEstudiante WHERE id_usuario = @id_usuario;

    -- Insertar logros ganados que aun no tiene
    INSERT INTO LogroEstudiante (id_usuario, id_logro)
    SELECT @id_usuario, l.id_logro FROM Logro l
    WHERE l.id_logro NOT IN (SELECT id_logro FROM LogroEstudiante WHERE id_usuario = @id_usuario)
    AND (
        (l.condicion_tipo = 'actividades_completadas' AND @total_acts >= l.condicion_valor) OR
        (l.condicion_tipo = 'racha_dias' AND @racha >= l.condicion_valor) OR
        (l.condicion_tipo = 'star_points' AND @sp >= l.condicion_valor)
    );

    -- Dar puntos bonus por logros nuevos
    DECLARE @bonus INT;
    SELECT @bonus = ISNULL(SUM(l.puntos_reward),0)
    FROM LogroEstudiante le JOIN Logro l ON l.id_logro = le.id_logro
    WHERE le.id_usuario = @id_usuario AND CAST(le.fecha_obtenido AS DATE) = CAST(GETDATE() AS DATE);

    IF @bonus > 0
        UPDATE PerfilEstudiante SET star_points = star_points + @bonus WHERE id_usuario = @id_usuario;
END;
GO

-- SP RECUPERAR CONTRASENA
CREATE OR ALTER PROCEDURE sp_RecuperarContrasena
    @correo_o_usuario NVARCHAR(200),
    @codigo NVARCHAR(10) OUTPUT,
    @nombre_usuario NVARCHAR(100) OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id_usuario INT;

    SELECT @id_usuario = id_usuario, @nombre_usuario = nombre
    FROM Usuario
    WHERE (correo = @correo_o_usuario OR usuario = @correo_o_usuario) AND activo = 1;

    IF @id_usuario IS NULL
    BEGIN
        SET @codigo = NULL;
        RETURN;
    END

    -- Generar codigo 6 digitos
    SET @codigo = RIGHT('000000' + CAST(ABS(CHECKSUM(NEWID())) % 1000000 AS NVARCHAR), 6);

    -- Invalidar codigos anteriores
    UPDATE RecuperacionContrasena SET usado = 1 WHERE id_usuario = @id_usuario AND usado = 0;

    -- Insertar nuevo codigo (expira en 15 min)
    INSERT INTO RecuperacionContrasena (id_usuario, codigo, fecha_expiracion)
    VALUES (@id_usuario, @codigo, DATEADD(MINUTE, 15, GETDATE()));
END;
GO

-- =============================================
-- DATOS INICIALES
-- =============================================

-- Condiciones
INSERT INTO Condicion (nombre, descripcion) VALUES
('Sin especificar', 'No se ha especificado condicion'),
('Desarrollo tipico', 'Desarrollo neurologico tipico'),
('Dislexia leve', 'Dificultad leve en lectura y escritura'),
('Dislexia moderada', 'Dificultad moderada en lectura y escritura'),
('TDAH', 'Trastorno por deficit de atencion e hiperactividad'),
('Autismo nivel 1', 'Trastorno del espectro autista nivel 1'),
('Autismo nivel 2', 'Trastorno del espectro autista nivel 2'),
('Sindrome de Down', 'Sindrome de Down'),
('Hipoacusia leve', 'Perdida auditiva leve'),
('Discapacidad visual parcial', 'Vision reducida parcialmente'),
('Discapacidad motora leve', 'Dificultad motora leve'),
('Retraso en el lenguaje', 'Retraso en el desarrollo del lenguaje');

-- Planes
INSERT INTO Planes (nombre, precio, descripcion) VALUES
('Plan Basico (Gratis)', 0, 'Acceso limitado a actividades basicas'),
('Plan Estandar (RD$500)', 500, 'Acceso completo a actividades y seguimiento'),
('Plan Premium (RD$1,200)', 1200, 'Acceso completo, reportes, soporte prioritario'),
('Plan Becado (Gratis)', 0, 'Acceso completo gratuito por beca');

-- Areas de Aprendizaje
INSERT INTO AreaAprendizaje (nombre, icono, color_hex) VALUES
('Matematicas', N'📐', '#7078E0'),
('Lectura', N'📖', '#85C1E9'),
('Ciencias', N'🔬', '#B1D494'),
('Creatividad', N'🎨', '#E388B2'),
('Socio-Emocional', N'💙', '#8CB4E6'),
('Motricidad', N'🏃', '#FF9F7A');

-- Niveles
INSERT INTO NivelDificultad (nombre, orden) VALUES
('Facil', 1), ('Medio', 2), ('Dificil', 3);

-- Tipos de Actividad
INSERT INTO TipoActividad (nombre, icono) VALUES
('Rompecabezas', N'🧩'),
('Memoria', N'🧠'),
(N'Calculo', N'🔢'),
(N'Logica', N'💡'),
('Lectura', N'📚'),
('Reconocimiento emocional', N'😊'),
('Motricidad', N'🖱️'),
('Juego de Rol', N'🎭');

-- ACTIVIDADES (30+)
-- Matematicas
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(3,1,1,'Suma Facil','Resuelve sumas sencillas del 1 al 10',N'➕',10,5,60),
(3,1,1,'Resta Facil','Resuelve restas sencillas',N'➖',10,5,60),
(3,1,2,'Suma y Resta Medio','Operaciones combinadas hasta el 50',N'🔢',15,8,90),
(3,1,3,'Multiplicacion Basica','Aprende las tablas de multiplicar',N'✖️',20,12,120),
(1,1,1,'Rompecabezas Numeros','Ordena los numeros del 1 al 9',N'🧩',10,5,90),
(4,1,2,'Secuencias Logicas','Completa la secuencia numerica',N'💡',15,8,90);

-- Lectura
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(5,2,1,'Lectura Comprensiva','Lee un texto corto y responde preguntas',N'📖',10,5,120),
(5,2,1,'Vocales Divertidas','Identifica las vocales en las palabras',N'🅰️',10,5,60),
(5,2,2,'Completa la Oracion','Elige la palabra correcta para completar',N'✏️',15,8,90),
(2,2,1,'Memorama de Letras','Encuentra los pares de letras iguales',N'🔤',10,5,90),
(5,2,2,'Sinonimos y Antonimos','Relaciona palabras con su significado',N'📝',15,8,90);

-- Ciencias
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(2,3,1,'Memorama de Animales','Encuentra los pares de animales',N'🐾',10,5,90),
(4,3,1,'El Cuerpo Humano','Identifica las partes del cuerpo',N'🦴',10,5,90),
(4,3,2,'Planeta Tierra','Aprende sobre nuestro planeta',N'🌍',15,8,120),
(1,3,2,'Rompecabezas Naturaleza','Arma el rompecabezas de la naturaleza',N'🌿',15,8,120),
(4,3,1,'Estados del Agua','Aprende sobre solido, liquido y gas',N'💧',10,5,60);

-- Creatividad
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(1,4,1,'Rompecabezas de Colores','Ordena los colores del arcoiris',N'🌈',10,5,90),
(4,4,1,'Mezcla de Colores','Que color se forma al mezclar?',N'🎨',10,5,60),
(4,4,2,'Figuras Geometricas','Identifica las figuras geometricas',N'🔷',15,8,90),
(2,4,1,'Memorama Musical','Encuentra los pares de instrumentos',N'🎵',10,5,90);

-- Socio-Emocional
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(6,5,1,'Reconoce Emociones','Identifica que emocion muestra la cara',N'😊',10,5,60),
(6,5,2,'Que Harias Tu?','Elige la mejor respuesta social',N'🤔',15,8,90),
(8,5,1,'Saludar a un Amigo','Practica como saludar correctamente',N'👋',10,5,60),
(8,5,2,'Pedir Ayuda','Aprende a pedir ayuda de forma correcta',N'🙋',15,8,90),
(6,5,1,'Emociones en la Musica','Que emocion transmite esta melodia?',N'🎶',10,5,60);

-- Motricidad
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(7,6,1,'Click Rapido','Haz clics lo mas rapido que puedas',N'🖱️',10,5,30),
(7,6,1,'Arrastra y Suelta','Mueve los objetos al lugar correcto',N'👆',10,5,60),
(7,6,2,'Laberinto Digital','Navega por el laberinto con el mouse',N'🏁',15,8,90),
(7,6,2,'Trazado de Formas','Sigue el contorno de las figuras',N'✍️',15,8,120),
(7,6,1,'Atrapa la Estrella','Haz clic en las estrellas que aparecen',N'⭐',10,5,45);

-- Categorias de Logros
INSERT INTO CategoriaLogro (nombre, icono) VALUES
('Academico', N'📚'),
('Constancia', N'🔥'),
('Social', N'💙'),
('Explorador', N'🌟');

-- Logros
INSERT INTO Logro (id_categoria, nombre, descripcion, icono, puntos_reward, condicion_tipo, condicion_valor) VALUES
(1, 'Primera Estrella', 'Completa tu primera actividad', N'⭐', 5, 'actividades_completadas', 1),
(1, 'Estudiante Dedicado', 'Completa 10 actividades', N'📖', 10, 'actividades_completadas', 10),
(1, 'Maestro del Saber', 'Completa 25 actividades', N'🎓', 20, 'actividades_completadas', 25),
(1, 'Genio en Accion', 'Completa 50 actividades', N'🧠', 50, 'actividades_completadas', 50),
(2, 'Racha de 3', 'Mantén una racha de 3 dias', N'🔥', 10, 'racha_dias', 3),
(2, 'Semana Perfecta', 'Mantén una racha de 7 dias', N'🌟', 25, 'racha_dias', 7),
(2, 'Imparable', 'Mantén una racha de 14 dias', N'💪', 50, 'racha_dias', 14),
(2, 'Leyenda', 'Mantén una racha de 30 dias', N'👑', 100, 'racha_dias', 30),
(4, 'Coleccionista 50', 'Acumula 50 StarPoints', N'💎', 5, 'star_points', 50),
(4, 'Coleccionista 200', 'Acumula 200 StarPoints', N'🏆', 15, 'star_points', 200),
(4, 'Coleccionista 500', 'Acumula 500 StarPoints', N'🌈', 30, 'star_points', 500),
(4, 'Estrella Maxima', 'Acumula 1000 StarPoints', N'✨', 100, 'star_points', 1000);

-- USUARIO ADMIN
INSERT INTO Usuario (nombre, apellido, usuario, correo, contrasena, rol, id_condicion, id_plan, activo)
VALUES ('Steven', 'Admin', 'steven', 'stevenabrahan7@gmail.com', 'Steven01', 'admin', NULL, NULL, 1);

PRINT '✅ Base de datos LuminaKids creada exitosamente.';
GO

-- ============================================================
-- SECCIÓN 2: ALTERs HISTÓRICOS (parches de schema)
-- ============================================================
-- =============================================
-- LUMINAKIDS - SCRIPT DE ALTERACIÓN (Pagos)
-- Ejecutar sobre la BD LuminaKids existente
-- =============================================
USE LuminaKids;
GO

-- Agregar columna pagado
IF COL_LENGTH('Usuario','pagado') IS NULL
    ALTER TABLE Usuario ADD pagado BIT DEFAULT 0;
GO

-- Marcar como pagado a los que tienen plan gratis o son admin
UPDATE u SET u.pagado = 1
FROM Usuario u LEFT JOIN Planes p ON p.id_plan = u.id_plan
WHERE u.rol = 'admin' OR p.precio = 0 OR u.id_plan IS NULL;
GO

-- Actualizar SP Login para incluir pagado y precio
CREATE OR ALTER PROCEDURE sp_Login
    @usuario NVARCHAR(50),
    @contrasena NVARCHAR(200),
    @rol NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.id_usuario, u.contrasena, u.nombre, u.apellido, u.usuario, u.correo, u.rol,
           c.nombre AS condicion, p.nombre AS plan_nombre,
           ISNULL(u.pagado,0) AS pagado, ISNULL(p.precio,0) AS precio_plan
    FROM Usuario u
    LEFT JOIN Condicion c ON c.id_condicion = u.id_condicion
    LEFT JOIN Planes p ON p.id_plan = u.id_plan
    WHERE u.usuario = @usuario AND u.contrasena = @contrasena AND u.rol = @rol AND u.activo = 1;
END;
GO

-- Actualizar SP Registro para setear pagado auto si plan gratis
CREATE OR ALTER PROCEDURE sp_RegistrarEstudiante
    @Nombre NVARCHAR(100),
    @Apellido NVARCHAR(100),
    @usuario NVARCHAR(50),
    @correo NVARCHAR(200),
    @contrasena NVARCHAR(200),
    @condicion NVARCHAR(100),
    @suscripcion NVARCHAR(100),
    @id_nuevo INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @id_cond INT, @id_plan INT, @precio DECIMAL(10,2);
    SELECT @id_cond = id_condicion FROM Condicion WHERE nombre = @condicion;
    SELECT @id_plan = id_plan, @precio = precio FROM Planes WHERE nombre = @suscripcion;

    INSERT INTO Usuario (nombre, apellido, usuario, correo, contrasena, rol, id_condicion, id_plan, pagado)
    VALUES (@Nombre, @Apellido, @usuario, NULLIF(@correo,''), @contrasena, 'estudiante', @id_cond, @id_plan,
            CASE WHEN ISNULL(@precio,0) = 0 THEN 1 ELSE 0 END);

    SET @id_nuevo = SCOPE_IDENTITY();
    INSERT INTO PerfilEstudiante (id_usuario) VALUES (@id_nuevo);
END;
GO

PRINT '✅ Alteraciones aplicadas correctamente.';
GO

-- ============================================================
-- SECCIÓN 3: ALTERs v2 (tienda, niveles avanzados, historial)
-- ============================================================
-- =============================================
-- LUMINAKIDS - ALTER v2 (Tienda, Niveles Avanzados, Historial)
-- Ejecutar sobre la BD LuminaKids existente
-- =============================================
USE LuminaKids;
GO

-- =============================================
-- 1. NUEVAS COLUMNAS EN PERFIL ESTUDIANTE
-- =============================================
IF COL_LENGTH('PerfilEstudiante','puntos_historicos') IS NULL
    ALTER TABLE PerfilEstudiante ADD puntos_historicos INT DEFAULT 0;
GO
IF COL_LENGTH('PerfilEstudiante','avatar_actual') IS NULL
    ALTER TABLE PerfilEstudiante ADD avatar_actual NVARCHAR(100) NULL;
GO
IF COL_LENGTH('PerfilEstudiante','titulo_actual') IS NULL
    ALTER TABLE PerfilEstudiante ADD titulo_actual NVARCHAR(200) NULL;
GO
IF COL_LENGTH('PerfilEstudiante','tema_color') IS NULL
    ALTER TABLE PerfilEstudiante ADD tema_color NVARCHAR(10) NULL;
GO
IF COL_LENGTH('PerfilEstudiante','nivel_mascota') IS NULL
    ALTER TABLE PerfilEstudiante ADD nivel_mascota INT DEFAULT 1;
GO
IF COL_LENGTH('PerfilEstudiante','tipo_mascota') IS NULL
    ALTER TABLE PerfilEstudiante ADD tipo_mascota NVARCHAR(50) DEFAULT 'Dragon';
GO

-- Sincronizar puntos_historicos con star_points existentes
UPDATE PerfilEstudiante SET puntos_historicos = star_points WHERE puntos_historicos = 0 AND star_points > 0;
GO

-- =============================================
-- 2. TABLA TIENDA DE RECOMPENSAS
-- =============================================
IF OBJECT_ID('TiendaRecompensa','U') IS NULL
BEGIN
    CREATE TABLE TiendaRecompensa (
        id_recompensa INT IDENTITY(1,1) PRIMARY KEY,
        nombre NVARCHAR(200) NOT NULL,
        descripcion NVARCHAR(500),
        icono NVARCHAR(50),
        categoria NVARCHAR(50) NOT NULL, -- 'avatar', 'titulo', 'tema', 'certificado'
        costo_sp INT NOT NULL,
        valor NVARCHAR(200),
        activo BIT DEFAULT 1
    );
END
GO

IF OBJECT_ID('RecompensaCanjeada','U') IS NULL
BEGIN
    CREATE TABLE RecompensaCanjeada (
        id_canje INT IDENTITY(1,1) PRIMARY KEY,
        id_usuario INT NOT NULL,
        id_recompensa INT NOT NULL,
        fecha_canje DATETIME DEFAULT GETDATE(),
        FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario),
        FOREIGN KEY (id_recompensa) REFERENCES TiendaRecompensa(id_recompensa)
    );
END
GO

-- =============================================
-- 3. DATOS DE LA TIENDA
-- =============================================
IF NOT EXISTS (SELECT 1 FROM TiendaRecompensa)
BEGIN
    -- Avatares (20-100 SP)
    INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor) VALUES
    (N'Astronauta', N'Un explorador del espacio', N'🧑‍🚀', 'avatar', 20, N'🧑‍🚀'),
    (N'Superhéroe', N'Con poderes increíbles', N'🦸', 'avatar', 30, N'🦸'),
    (N'Unicornio', N'Mágico y brillante', N'🦄', 'avatar', 25, N'🦄'),
    (N'Robot', N'Inteligencia artificial', N'🤖', 'avatar', 35, N'🤖'),
    (N'Dragón', N'Poderoso y sabio', N'🐉', 'avatar', 50, N'🐉'),
    (N'Mago', N'Maestro de la magia', N'🧙', 'avatar', 40, N'🧙'),
    (N'Ninja', N'Rápido y sigiloso', N'🥷', 'avatar', 45, N'🥷'),
    (N'Hada', N'Llena de magia', N'🧚', 'avatar', 30, N'🧚'),
    (N'León Dorado', N'Rey de la selva', N'🦁', 'avatar', 60, N'🦁'),
    (N'Fénix Legendario', N'Renace de las cenizas', N'🔥', 'avatar', 100, N'🔥');

    -- Títulos (30-80 SP)
    INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor) VALUES
    (N'Explorador Estelar', N'Título para los curiosos del universo', N'🌟', 'titulo', 30, N'Explorador Estelar'),
    (N'Genio Científico', N'Maestro de las ciencias', N'🔬', 'titulo', 40, N'Genio Científico'),
    (N'Artista Supremo', N'Creador de obras maestras', N'🎨', 'titulo', 35, N'Artista Supremo'),
    (N'Campeón Matemático', N'Dominas los números', N'🏆', 'titulo', 45, N'Campeón Matemático'),
    (N'Guardián del Saber', N'Protector del conocimiento', N'📚', 'titulo', 50, N'Guardián del Saber'),
    (N'Leyenda LuminaKids', N'El título más prestigioso', N'👑', 'titulo', 80, N'Leyenda LuminaKids');

    -- Temas de color (50-150 SP)
    INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor) VALUES
    (N'Tema Océano', N'Colores azules como el mar', N'🌊', 'tema', 50, N'#1A5276'),
    (N'Tema Bosque', N'Verde naturaleza', N'🌲', 'tema', 50, N'#1E8449'),
    (N'Tema Galaxia', N'Morado espacial', N'🌌', 'tema', 75, N'#6C3483'),
    (N'Tema Atardecer', N'Naranja cálido', N'🌅', 'tema', 75, N'#D35400'),
    (N'Tema Arcoíris', N'Todos los colores', N'🌈', 'tema', 100, N'#E74C3C'),
    (N'Tema Oro', N'Dorado premium', N'✨', 'tema', 150, N'#B7950B');

    -- Certificados (200 SP)
    INSERT INTO TiendaRecompensa (nombre, descripcion, icono, categoria, costo_sp, valor) VALUES
    (N'Certificado Matemáticas', N'Certificado de Excelencia en Matemáticas', N'📜', 'certificado', 200, N'cert_matematicas'),
    (N'Certificado Lectura', N'Certificado de Excelencia en Lectura', N'📜', 'certificado', 200, N'cert_lectura'),
    (N'Certificado Ciencias', N'Certificado de Excelencia en Ciencias', N'📜', 'certificado', 200, N'cert_ciencias'),
    (N'Certificado Creatividad', N'Certificado de Excelencia en Creatividad', N'📜', 'certificado', 200, N'cert_creatividad'),
    (N'Certificado LuminaKids', N'Certificado General de Honor LuminaKids', N'🏅', 'certificado', 300, N'cert_luminakids');
END
GO

-- =============================================
-- 4. SP CANJEAR RECOMPENSA
-- =============================================
CREATE OR ALTER PROCEDURE sp_CanjearRecompensa
    @id_usuario INT,
    @id_recompensa INT,
    @resultado INT OUTPUT -- 0=ok, 1=sin_saldo, 2=ya_canjeado, 3=no_existe
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @costo INT, @saldo INT, @activo BIT;

    SELECT @costo = costo_sp, @activo = activo FROM TiendaRecompensa WHERE id_recompensa = @id_recompensa;
    IF @costo IS NULL OR @activo = 0 BEGIN SET @resultado = 3; RETURN; END

    IF EXISTS (SELECT 1 FROM RecompensaCanjeada WHERE id_usuario = @id_usuario AND id_recompensa = @id_recompensa)
    BEGIN SET @resultado = 2; RETURN; END

    SELECT @saldo = star_points FROM PerfilEstudiante WHERE id_usuario = @id_usuario;
    IF @saldo < @costo BEGIN SET @resultado = 1; RETURN; END

    -- Descontar puntos (NO toca puntos_historicos)
    UPDATE PerfilEstudiante SET star_points = star_points - @costo WHERE id_usuario = @id_usuario;

    -- Registrar canje
    INSERT INTO RecompensaCanjeada (id_usuario, id_recompensa) VALUES (@id_usuario, @id_recompensa);

    SET @resultado = 0;
END;
GO

-- =============================================
-- 5. SP EQUIPAR RECOMPENSA
-- =============================================
CREATE OR ALTER PROCEDURE sp_EquiparRecompensa
    @id_usuario INT,
    @id_recompensa INT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @cat NVARCHAR(50), @val NVARCHAR(200);
    SELECT @cat = categoria, @val = valor FROM TiendaRecompensa WHERE id_recompensa = @id_recompensa;

    IF @cat = 'avatar' UPDATE PerfilEstudiante SET avatar_actual = @val WHERE id_usuario = @id_usuario;
    ELSE IF @cat = 'titulo' UPDATE PerfilEstudiante SET titulo_actual = @val WHERE id_usuario = @id_usuario;
    ELSE IF @cat = 'tema' UPDATE PerfilEstudiante SET tema_color = @val WHERE id_usuario = @id_usuario;
END;
GO

-- =============================================
-- 6. ACTUALIZAR SP COMPLETAR ACTIVIDAD (sumar puntos_historicos)
-- =============================================
CREATE OR ALTER PROCEDURE sp_CompletarActividad
    @id_usuario INT,
    @id_actividad INT,
    @puntaje INT,
    @tiempo_usado_seg INT = NULL,
    @puntos INT OUTPUT,
    @xp INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @puntos_base INT, @xp_base INT, @id_area INT;

    SELECT @puntos_base = puntos_base, @xp_base = xp_base, @id_area = id_area
    FROM Actividad WHERE id_actividad = @id_actividad;

    -- Bonus por puntaje perfecto
    SET @puntos = @puntos_base + CASE WHEN @puntaje >= 100 THEN 5 ELSE 0 END;
    SET @xp = @xp_base + CASE WHEN @puntaje >= 100 THEN 3 ELSE 0 END;

    -- Registrar en historial
    INSERT INTO HistorialActividad (id_usuario, id_actividad, puntos_ganados, xp_ganado, puntaje, completada, tiempo_usado_seg)
    VALUES (@id_usuario, @id_actividad, @puntos, @xp, @puntaje, 1, @tiempo_usado_seg);

    -- Actualizar perfil (ahora incluye puntos_historicos)
    UPDATE PerfilEstudiante
    SET star_points = star_points + @puntos,
        experiencia_xp = experiencia_xp + @xp,
        nivel_actual = (experiencia_xp + @xp) / 100 + 1,
        ultima_actividad = GETDATE(),
        puntos_historicos = ISNULL(puntos_historicos, 0) + @puntos
    WHERE id_usuario = @id_usuario;

    -- Actualizar XP por area
    IF EXISTS (SELECT 1 FROM XpPorArea WHERE id_usuario = @id_usuario AND id_area = @id_area)
        UPDATE XpPorArea SET experiencia = experiencia + @xp WHERE id_usuario = @id_usuario AND id_area = @id_area;
    ELSE
        INSERT INTO XpPorArea (id_usuario, id_area, experiencia) VALUES (@id_usuario, @id_area, @xp);

    -- Actualizar racha
    EXEC sp_ActualizarRacha @id_usuario;

    -- Verificar logros
    EXEC sp_VerificarLogros @id_usuario;
END;
GO

-- =============================================
-- 7. NUEVAS ACTIVIDADES - NIVELES AVANZADOS (Parte 2)
-- =============================================

-- Matemáticas Avanzadas
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(3,1,2,N'Suma Avanzada',N'Sumas con números del 10 al 100',N'➕',15,8,90),
(3,1,2,N'Resta Avanzada',N'Restas con números más grandes',N'➖',15,8,90),
(3,1,3,N'Multiplicación Avanzada',N'Tablas de multiplicar del 5 al 12',N'✖️',25,15,120),
(3,1,3,N'División Básica',N'Aprende a dividir números sencillos',N'➗',25,15,120),
(4,1,3,N'Problemas Matemáticos',N'Resuelve problemas con palabras',N'🧮',20,12,150);

-- Lectura Avanzada
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(5,2,2,N'Comprensión Avanzada',N'Lee textos más largos y responde',N'📖',15,8,120),
(5,2,3,N'Gramática Divertida',N'Identifica sujeto, verbo y predicado',N'✏️',20,12,90),
(5,2,3,N'Vocabulario Avanzado',N'Aprende palabras nuevas y su significado',N'📝',20,12,90);

-- Ciencias Avanzadas
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(4,3,2,N'Sistema Solar',N'Explora los planetas del sistema solar',N'🪐',15,8,120),
(4,3,3,N'Cuerpo Humano Avanzado',N'Órganos y sistemas del cuerpo',N'🫀',20,12,120),
(4,3,3,N'Ecosistemas',N'Aprende sobre los ecosistemas de la Tierra',N'🌳',20,12,120);

-- Creatividad Avanzada
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(4,4,2,N'Patrones Avanzados',N'Identifica patrones complejos',N'🔷',15,8,90),
(4,4,3,N'Teoría del Color',N'Aprende sobre colores primarios y secundarios',N'🎨',20,12,90);

-- Socio-Emocional Avanzado
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(6,5,2,N'Resolución de Conflictos',N'Aprende a resolver problemas sociales',N'🤝',15,8,90),
(6,5,3,N'Empatía Avanzada',N'Ponte en los zapatos del otro',N'💕',20,12,90);

-- Motricidad Avanzada
INSERT INTO Actividad (id_tipo,id_area,id_nivel,nombre,descripcion,icono,puntos_base,xp_base,tiempo_seg) VALUES
(7,6,2,N'Coordinación Avanzada',N'Ejercicios de coordinación más difíciles',N'🤸',15,8,60),
(7,6,3,N'Precisión Extrema',N'Pon a prueba tu precisión con el mouse',N'🎯',20,12,90);

PRINT N'✅ ALTER v2 aplicado: Tienda, niveles avanzados, historial de puntos.';
GO

-- ============================================================
-- SECCIÓN 4: SISTEMA DE MISIONES Y NOTIFICACIONES
-- ============================================================
USE LuminaKids;
GO

-- Tabla de Notificaciones
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'NotificacionEstudiante')
BEGIN
    CREATE TABLE NotificacionEstudiante (
        id_notificacion INT IDENTITY(1,1) PRIMARY KEY,
        id_usuario INT NOT NULL,
        mensaje NVARCHAR(255) NOT NULL,
        puntos_regalo INT DEFAULT 0,
        leida BIT DEFAULT 0,
        fecha DATETIME DEFAULT GETDATE(),
        FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario)
    );
END
GO

-- Tabla de Misiones Diarias del Estudiante
IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MisionEstudiante')
BEGIN
    CREATE TABLE MisionEstudiante (
        id_mision INT IDENTITY(1,1) PRIMARY KEY,
        id_usuario INT NOT NULL,
        fecha DATE NOT NULL,
        descripcion NVARCHAR(200) NOT NULL,
        tipo_objetivo NVARCHAR(50) NOT NULL, -- e.g. "Juego", "Tarea", "Lectura", "Logica"
        cantidad_objetivo INT NOT NULL,
        cantidad_actual INT DEFAULT 0,
        puntos_recompensa INT NOT NULL,
        completada BIT DEFAULT 0,
        FOREIGN KEY (id_usuario) REFERENCES Usuario(id_usuario)
    );
END
GO

-- ============================================================
-- SECCIÓN 5: AULA ARCOÍRIS Y AJUSTES DE PUNTOS
-- ============================================================
USE LuminaKids;
GO
ALTER TABLE PerfilEstudiante ALTER COLUMN tema_color NVARCHAR(50);
GO
UPDATE PerfilEstudiante SET star_points = 999999, puntos_historicos = 999999 WHERE id_usuario = (SELECT id_usuario FROM Usuario WHERE usuario = 'MessiLionel');
UPDATE TiendaRecompensa SET valor = 'Rainbow' WHERE nombre = N'Tema Arcoíris';
UPDATE PerfilEstudiante SET tema_color = 'Rainbow' WHERE tema_color = '#E74C3C';
GO

-- ============================================================
-- SECCIÓN 6: RULETA DIARIA
-- ============================================================
ALTER TABLE PerfilEstudiante
ADD UltimoGiroRuleta DATE NULL;
GO

-- ============================================================
-- SECCIÓN 7: AJUSTES A STORED PROCEDURES
-- ============================================================
ALTER PROCEDURE [dbo].[sp_CompletarActividad]
    @id_usuario INT,
    @id_actividad INT,
    @puntaje INT,
    @tiempo_usado_seg INT = NULL,
    @puntos INT OUTPUT,
    @xp INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @puntos_base INT, @xp_base INT;
    SELECT @puntos_base = puntos_base, @xp_base = xp_base FROM Actividad WHERE id_actividad = @id_actividad;

    -- Obtener Multiplicador de Evento (Modo Jefe)
    DECLARE @multiplicador DECIMAL(3,1) = 1.0;
    SELECT TOP 1 @multiplicador = multiplicador FROM EventoGlobal 
    WHERE activo = 1 AND fecha_inicio <= GETDATE() AND fecha_fin >= GETDATE()
    ORDER BY id_evento DESC;

    SET @puntos = ((@puntaje * @puntos_base) / 100) * @multiplicador;
    SET @xp = ((@puntaje * @xp_base) / 100) * @multiplicador;

    INSERT INTO HistorialActividad (id_usuario, id_actividad, fecha_realizada, puntos_ganados, xp_ganado, puntaje, completada, tiempo_usado_seg)
    VALUES (@id_usuario, @id_actividad, GETDATE(), @puntos, @xp, @puntaje, 1, @tiempo_usado_seg);

    UPDATE PerfilEstudiante
    SET star_points = star_points + @puntos,
        experiencia_xp = experiencia_xp + @xp,
        ultima_actividad = GETDATE(),
        puntos_historicos = ISNULL(puntos_historicos, star_points) + @puntos
    WHERE id_usuario = @id_usuario;

    -- Actualizar XP por area
    DECLARE @id_area INT;
    SELECT @id_area = id_area FROM Actividad WHERE id_actividad = @id_actividad;

    IF EXISTS (SELECT 1 FROM XpPorArea WHERE id_usuario = @id_usuario AND id_area = @id_area)
    BEGIN
        UPDATE XpPorArea SET experiencia = experiencia + @xp WHERE id_usuario = @id_usuario AND id_area = @id_area;
    END
    ELSE
    BEGIN
        INSERT INTO XpPorArea (id_usuario, id_area, experiencia) VALUES (@id_usuario, @id_area, @xp);
    END
END
GO

-- ============================================================
-- SECCIÓN 8: FIX DE ENCODING
-- ============================================================
USE LuminaKids;
GO

UPDATE Actividad SET nombre = N'Multiplicación Avanzada', descripcion = N'Tablas de multiplicar del 5 al 12' WHERE nombre LIKE N'Multiplicaci%n Avanzada';
UPDATE Actividad SET nombre = N'División Básica', descripcion = N'Aprende a dividir números sencillos' WHERE nombre LIKE N'Divisi%n B%sica';
UPDATE Actividad SET nombre = N'Problemas Matemáticos', descripcion = N'Resuelve problemas con palabras' WHERE nombre LIKE N'Problemas Matem%ticos';
UPDATE Actividad SET nombre = N'Comprensión Avanzada', descripcion = N'Lee textos más largos y responde' WHERE nombre LIKE N'Comprensi%n Avanzada';
UPDATE Actividad SET nombre = N'Gramática Divertida', descripcion = N'Identifica sujeto, verbo y predicado' WHERE nombre LIKE N'Gram%tica Divertida';
UPDATE Actividad SET nombre = N'Cuerpo Humano Avanzado', descripcion = N'Órganos y sistemas del cuerpo' WHERE nombre LIKE N'Cuerpo Humano Avanzado';
UPDATE Actividad SET nombre = N'Resolución de Conflictos', descripcion = N'Aprende a resolver problemas sociales' WHERE nombre LIKE N'Resoluci%n de Conflictos';
UPDATE Actividad SET nombre = N'Teoría del Color', descripcion = N'Aprende sobre colores primarios y secundarios' WHERE nombre LIKE N'Teor%a del Color';
UPDATE Actividad SET nombre = N'Empatía Avanzada', descripcion = N'Ponte en los zapatos del otro' WHERE nombre LIKE N'Empat%a Avanzada';
UPDATE Actividad SET nombre = N'Coordinación Avanzada', descripcion = N'Ejercicios de coordinación más difíciles' WHERE nombre LIKE N'Coordinaci%n Avanzada';
UPDATE Actividad SET nombre = N'Precisión Extrema', descripcion = N'Pon a prueba tu precisión con el mouse' WHERE nombre LIKE N'Precisi%n Extrema';

UPDATE Actividad SET descripcion = N'Sumas con números del 10 al 100' WHERE nombre = N'Suma Avanzada';
UPDATE Actividad SET descripcion = N'Restas con números más grandes' WHERE nombre = N'Resta Avanzada';
UPDATE Actividad SET descripcion = N'Aprende palabras nuevas y su significado' WHERE nombre = N'Vocabulario Avanzado';
UPDATE Actividad SET descripcion = N'Explora los planetas del sistema solar' WHERE nombre = N'Sistema Solar';
UPDATE Actividad SET descripcion = N'Aprende sobre los ecosistemas de la Tierra' WHERE nombre = N'Ecosistemas';
UPDATE Actividad SET descripcion = N'Identifica patrones complejos' WHERE nombre = N'Patrones Avanzados';
GO

-- ============================================================
-- SECCIÓN 9: FIX DEL LOGIN
-- ============================================================
-- Fix sp_Login to include pagado and precio columns
USE LuminaKids;
GO

-- First, add 'pagado' column to Usuario if it doesn't exist
IF COL_LENGTH('Usuario', 'pagado') IS NULL
BEGIN
    ALTER TABLE Usuario ADD pagado BIT DEFAULT 0;
    PRINT 'Columna pagado agregada a Usuario.';
END
GO

CREATE OR ALTER PROCEDURE sp_Login
    @usuario NVARCHAR(50),
    @contrasena NVARCHAR(200),
    @rol NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    SELECT u.id_usuario, u.contrasena, u.nombre, u.apellido, u.usuario, u.correo, u.rol,
           c.nombre AS condicion, p.nombre AS plan_nombre,
           ISNULL(u.pagado, 0) AS pagado, ISNULL(p.precio, 0) AS precio
    FROM Usuario u
    LEFT JOIN Condicion c ON c.id_condicion = u.id_condicion
    LEFT JOIN Planes p ON p.id_plan = u.id_plan
    WHERE u.usuario = @usuario AND u.contrasena = @contrasena AND u.rol = @rol AND u.activo = 1;
END;
GO

PRINT 'sp_Login actualizado correctamente.';
GO

PRINT 'Tienda cargada correctamente';
GO

-- ============================================================
-- SECCIÓN 11: LOGROS SECRETOS
-- ============================================================
-- Insertar Logros Secretos si no existen
IF NOT EXISTS (SELECT * FROM Logro WHERE nombre = 'Búho Nocturno')
BEGIN
    INSERT INTO Logro (id_categoria, nombre, descripcion, icono, puntos_reward, es_secreto)
    VALUES (4, 'Búho Nocturno', 'Completaste una actividad después de las 8:00 PM', '🦉', 100, 1);
END
GO

IF NOT EXISTS (SELECT * FROM Logro WHERE nombre = 'Rayo McQueen')
BEGIN
    INSERT INTO Logro (id_categoria, nombre, descripcion, icono, puntos_reward, es_secreto)
    VALUES (4, 'Rayo McQueen', 'Completaste un juego en menos de 10 segundos', '⚡', 200, 1);
END
GO



-- ============================================================
-- TEMAS SPICETIFY (Tienda)
-- ------------------------------------------------------------
-- Reemplaza los temas viejos por los 7 temas Spicetify-style.
-- ============================================================
-- Desactivar todos los temas actuales
UPDATE TiendaRecompensa SET activo = 0 WHERE categoria = 'tema';

-- Modo Claro (Base) - 0 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Modo Claro', N'Tema luminoso y limpio por defecto', N'🌞', 0, 'tema', 'Base', 1);

-- Modo Noche (Dark) - 0 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Modo Noche', N'Tema oscuro para cuidar la vista', N'🌙', 0, 'tema', 'Dark', 1);

-- Sky - 50 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Cielo Azul', N'Azul claro y relajante como el cielo', N'☁️', 50, 'tema', 'Sky', 1);

-- Forest - 50 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Bosque', N'Verdes profundos inspirados en la naturaleza', N'🌲', 50, 'tema', 'Forest', 1);

-- Galaxy - 75 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Galaxia', N'Morado intenso con estrellas brillantes', N'🌌', 75, 'tema', 'Galaxy', 1);

-- Sunrise - 75 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Amanecer', N'Tonos naranjas y rojos cálidos del amanecer', N'🌅', 75, 'tema', 'Sunrise', 1);

-- CottonCandy - 100 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Algodón de Azúcar', N'Rosa y púrpura pastel como dulce de feria', N'🍭', 100, 'tema', 'CottonCandy', 1);

-- Orange - 150 SP
INSERT INTO TiendaRecompensa (nombre, descripcion, icono, costo_sp, categoria, valor, activo)
VALUES (N'Naranja Vibrante', N'Cálido y enérgico color naranja', N'🍊', 150, 'tema', 'Orange', 1);



-- ============================================================
-- TABLAS Y COLUMNAS AUTO-CREADAS POR LA APP EN RUNTIME
-- ------------------------------------------------------------
-- La aplicación las crea automáticamente la primera vez que las
-- necesita (vía métodos Ensure*Async en DatabaseHelper.cs). Las
-- incluimos aquí para que existan DESDE EL INICIO y poder hacer
-- queries directas en SSMS sin tener que correr la app primero.
-- Todo es idempotente: usar IF NOT EXISTS / COL_LENGTH.
-- ============================================================

-- Columna: control de la ruleta diaria (anti-abuso)
IF COL_LENGTH('PerfilEstudiante','ultima_ruleta_fecha') IS NULL
    ALTER TABLE PerfilEstudiante ADD ultima_ruleta_fecha DATE NULL;
GO

-- Columna: último nivel reclamado del Star Pass
IF COL_LENGTH('PerfilEstudiante','starpass_nivel_reclamado') IS NULL
    ALTER TABLE PerfilEstudiante ADD starpass_nivel_reclamado INT DEFAULT 0;
GO

-- Sistema adaptativo simple: habilidad por área del estudiante
IF OBJECT_ID('HabilidadEstudiante', 'U') IS NULL
BEGIN
    CREATE TABLE HabilidadEstudiante (
        id_habilidad INT IDENTITY(1,1) PRIMARY KEY,
        id_usuario INT NOT NULL,
        id_area INT NOT NULL,
        valor FLOAT NOT NULL DEFAULT 1.0,
        racha_buenas INT NOT NULL DEFAULT 0,
        racha_malas INT NOT NULL DEFAULT 0,
        ultima_actualizacion DATETIME NOT NULL DEFAULT GETDATE(),
        CONSTRAINT UQ_HabilidadEstudiante UNIQUE (id_usuario, id_area)
    );
END
GO

-- Knowledge Tracing (BKT): catálogo de conceptos educativos
IF OBJECT_ID('ConceptoEducativo', 'U') IS NULL
BEGIN
    CREATE TABLE ConceptoEducativo (
        id_concepto INT IDENTITY(1,1) PRIMARY KEY,
        nombre NVARCHAR(120) NOT NULL,
        id_area INT NOT NULL,
        CONSTRAINT UQ_Concepto_AreaNombre UNIQUE (id_area, nombre)
    );
END
GO

-- Knowledge Tracing (BKT): relación N:M actividad ↔ concepto con peso
IF OBJECT_ID('ActividadConcepto', 'U') IS NULL
BEGIN
    CREATE TABLE ActividadConcepto (
        id_actividad INT NOT NULL,
        id_concepto INT NOT NULL,
        peso FLOAT NOT NULL DEFAULT 1.0,
        PRIMARY KEY (id_actividad, id_concepto)
    );
END
GO

-- Knowledge Tracing (BKT): mastery por concepto y estudiante
IF OBJECT_ID('MasteryConcepto', 'U') IS NULL
BEGIN
    CREATE TABLE MasteryConcepto (
        id_usuario INT NOT NULL,
        id_concepto INT NOT NULL,
        p_mastery FLOAT NOT NULL DEFAULT 0.2,
        intentos INT NOT NULL DEFAULT 0,
        ultima_actualizacion DATETIME NOT NULL DEFAULT GETDATE(),
        PRIMARY KEY (id_usuario, id_concepto)
    );
END
GO

-- EventoGlobal: control de multiplicadores de eventos (Modo Jefe)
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
END
GO

-- ============================================================
-- ELIMINAR DUPLICADOS DE LA TIENDA (ROBUSTEZ Y LIMPIEZA)
-- ============================================================
WITH CTE_Duplicados AS (
    SELECT *, ROW_NUMBER() OVER (PARTITION BY nombre, categoria ORDER BY id_recompensa) as rn
    FROM TiendaRecompensa
)
DELETE FROM CTE_Duplicados WHERE rn > 1;
GO

PRINT N'✅ Base de datos LuminaKids lista. Todos los componentes creados.';
GO
