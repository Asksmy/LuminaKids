$connString = "Server=localhost\STEVEN;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;"
if (Test-Path "dbserver.txt") {
    $srv = (Get-Content "dbserver.txt").Trim()
    if ($srv) { $connString = "Server=$srv;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;" }
}

$sql = @"
-- Reclassify Laboratorio Cuántico by matching LIKE
UPDATE Actividad SET id_tipo = 8 WHERE nombre LIKE '%Laboratorio%';
"@

$connection = New-Object System.Data.SqlClient.SqlConnection($connString)
$command = New-Object System.Data.SqlClient.SqlCommand($sql, $connection)
$connection.Open()
$rowsAffected = $command.ExecuteNonQuery()
Write-Output "Database updated for Laboratorio. Rows affected: $rowsAffected"
$connection.Close()
