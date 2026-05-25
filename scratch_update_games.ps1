$connString = "Server=localhost\STEVEN;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;"
if (Test-Path "dbserver.txt") {
    $srv = (Get-Content "dbserver.txt").Trim()
    if ($srv) { $connString = "Server=$srv;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;" }
}

$sql = @"
-- 1. Insert "Atrapa Números" activity if it does not exist
IF NOT EXISTS (SELECT 1 FROM Actividad WHERE nombre = 'Atrapa Números')
BEGIN
    INSERT INTO Actividad (id_tipo, id_area, id_nivel, nombre, descripcion, icono, puntos_base, xp_base, tiempo_seg, activo)
    VALUES (7, 1, 1, N'Atrapa Números', N'Resuelve las operaciones matemáticas atrapando el número correcto en el cielo.', N'', 15, 8, 90, 1);
END

-- 2. Reclassify Secuencias Lógicas (from Lógica/Tarea to Rompecabezas/Juego)
UPDATE Actividad SET id_tipo = 1 WHERE nombre = 'Secuencias Logicas' OR nombre = 'Secuencias Lógicas';

-- 3. Reclassify Vocales Divertidas (from Lectura/Tarea to Rompecabezas/Juego)
UPDATE Actividad SET id_tipo = 1 WHERE nombre = 'Vocales Divertidas';

-- 4. Reclassify Sinónimos y Antónimos (from Lectura/Tarea to Memoria/Juego)
UPDATE Actividad SET id_tipo = 2 WHERE nombre = 'Sinonimos y Antonimos' OR nombre = 'Sinónimos y Antónimos';

-- 5. Reclassify Laboratorio Cuántico (from Lógica/Tarea to Juego de Rol/Juego)
UPDATE Actividad SET id_tipo = 8 WHERE nombre = 'Laboratorio Cuantico' OR nombre = 'Laboratorio Cuántico';

-- 6. Reclassify Mezcla de Colores (from Lógica/Tarea to Rompecabezas/Juego)
UPDATE Actividad SET id_tipo = 1 WHERE nombre = 'Mezcla de Colores';

-- 7. Reclassify Figuras Geométricas (from Lógica/Tarea to Rompecabezas/Juego)
UPDATE Actividad SET id_tipo = 1 WHERE nombre = 'Figuras Geometricas' OR nombre = 'Figuras Geométricas';

-- 8. Reclassify Reconoce Emociones (from Reconocimiento emocional/Tarea to Juego de Rol/Juego)
UPDATE Actividad SET id_tipo = 8 WHERE nombre = 'Reconoce Emociones';
"@

$connection = New-Object System.Data.SqlClient.SqlConnection($connString)
$command = New-Object System.Data.SqlClient.SqlCommand($sql, $connection)
$connection.Open()
$rowsAffected = $command.ExecuteNonQuery()
Write-Output "Database updated successfully. Rows affected: $rowsAffected"
$connection.Close()
