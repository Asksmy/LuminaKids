$connString = "Server=localhost\STEVEN;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;"
if (Test-Path "dbserver.txt") {
    $srv = (Get-Content "dbserver.txt").Trim()
    if ($srv) { $connString = "Server=$srv;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;" }
}

$query = @"
    SELECT a.id_actividad, ar.nombre AS Area, ta.nombre AS Tipo, a.nombre AS Actividad, a.activo
    FROM Actividad a
    JOIN AreaAprendizaje ar ON ar.id_area = a.id_area
    JOIN TipoActividad ta ON ta.id_tipo = a.id_tipo
    ORDER BY ar.nombre, ta.nombre
"@

$connection = New-Object System.Data.SqlClient.SqlConnection($connString)
$command = New-Object System.Data.SqlClient.SqlCommand($query, $connection)
$connection.Open()
$reader = $command.ExecuteReader()

while ($reader.Read()) {
    Write-Output "ID: $($reader['id_actividad']) | Area: $($reader['Area']) | Tipo: $($reader['Tipo']) | Actividad: $($reader['Actividad']) | Activo: $($reader['activo'])"
}

$connection.Close()
