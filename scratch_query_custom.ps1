$query = $args[0]
if (-not $query) {
    Write-Error "Please provide a SQL query as an argument."
    exit 1
}

$connString = "Server=localhost\STEVEN;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;"
if (Test-Path "dbserver.txt") {
    $srv = (Get-Content "dbserver.txt").Trim()
    if ($srv) { $connString = "Server=$srv;Database=LuminaKids;Trusted_Connection=True;TrustServerCertificate=True;" }
}

try {
    $conn = New-Object System.Data.SqlClient.SqlConnection($connString)
    $conn.Open()
    $cmd = $conn.CreateCommand()
    $cmd.CommandText = $query
    $reader = $cmd.ExecuteReader()
    
    $cols = @()
    for ($i = 0; $i -lt $reader.FieldCount; $i++) {
        $cols += $reader.GetName($i)
    }
    
    while ($reader.Read()) {
        $row = @()
        for ($i = 0; $i -lt $reader.FieldCount; $i++) {
            $val = $reader.GetValue($i)
            if ($val -eq [DBNull]::Value) { $val = "NULL" }
            $row += "$($cols[$i]): $val"
        }
        Write-Output ($row -join " | ")
    }
    $conn.Close()
} catch {
    Write-Error $_.Exception.Message
}
