$connString = "Server=localhost\STEVEN;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;"
if (Test-Path "dbserver.txt") {
    $srv = (Get-Content "dbserver.txt").Trim()
    if ($srv) { $connString = "Server=$srv;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;" }
}
$conn = New-Object System.Data.SqlClient.SqlConnection($connString)
$conn.Open()
$cmd = $conn.CreateCommand()
$cmd.CommandText = "SELECT id_recompensa, nombre, categoria, costo_sp, valor FROM TiendaRecompensa"
$reader = $cmd.ExecuteReader()
while ($reader.Read()) {
    $id = $reader['id_recompensa']
    $nom = $reader['nombre']
    $cat = $reader['categoria']
    $cost = $reader['costo_sp']
    $val = $reader['valor']
    Write-Output "ID: $id | Nombre: $nom | Categoria: $cat | Costo: $cost | Valor: $val"
}
$conn.Close()
