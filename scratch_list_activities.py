import pyodbc

conn_str = 'Driver={ODBC Driver 17 for SQL Server};Server=localhost\\STEVEN;Database=LuminaKids;Trusted_Connection=yes;'
try:
    conn = pyodbc.connect(conn_str)
except Exception:
    import os
    if os.path.exists('dbserver.txt'):
        srv = open('dbserver.txt').read().strip()
        if srv:
            conn_str = f'Driver={{ODBC Driver 17 for SQL Server}};Server={srv};Database=LuminaKids;Trusted_Connection=yes;'
            conn = pyodbc.connect(conn_str)

cursor = conn.cursor()
cursor.execute("""
    SELECT a.id_actividad, ar.nombre AS Area, ta.nombre AS Tipo, a.nombre AS Actividad, a.activo
    FROM Actividad a
    JOIN AreaAprendizaje ar ON ar.id_area = a.id_area
    JOIN TipoActividad ta ON ta.id_tipo = a.id_tipo
    ORDER BY ar.nombre, ta.nombre
""")

for row in cursor.fetchall():
    print(f"ID: {row[0]} | Area: {row[1]} | Tipo: {row[2]} | Actividad: {row[3]} | Activo: {row[4]}")
conn.close()
