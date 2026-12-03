# Inicialización del Proyecto

## Requisitos previos

1. .NET SDK 8.0 instalado.
2. Azure Functions Core Tools v4 instalado.
3. Azure CLI (`az`) instalado y autenticado (`az login`).
4. Cuenta de Azure con suscripción activa.
5. Git instalado.
6. MySQL 8.0 (local o Azure Database for MySQL Flexible Server).

## Paso 1: Clonar el repositorio

```powershell
git clone https://github.com/EriksonTheRed/backend-csharp-azure-functions-prototipo-comercio-electronico.git
cd backend-csharp-azure-functions-prototipo-comercio-electronico
Paso 2: Restaurar dependencias
dotnet restore
Paso 3: Configurar la cadena de conexión local
Copiar la plantilla y editarla con los datos de tu instancia MySQL:
Copy-Item local.settings.example.json local.settings.json
Editar local.settings.json y reemplazar los valores marcados con <>:
{
  "IsEncrypted": false,
  "Values": {
    "AzureWebJobsStorage": "UseDevelopmentStorage=true",
    "FUNCTIONS_WORKER_RUNTIME": "dotnet"
  },
  "ConnectionStrings": {
    "NpgsqlConnectionString": "Server=<servidor>;Database=servicio_web;Uid=<usuario>;Pwd=<contraseña>;SslMode=Preferred;"
  }
}
Paso 4: Crear la base de datos
Ejecutar el script crear_bd.sql en tu instancia MySQL:
mysql -u <usuario> -p < crear_bd.sql
Paso 5: Ejecutar localmente
func start
El servidor se levanta en http://localhost:7071. La terminal muestra la lista de funciones disponibles.
Paso 6: Probar con curl
Crear archivo de prueba:
'{"email":"prueba@correo.com","password":"123456","nombre":"Usuario","apellido_paterno":"Prueba","fecha_nacimiento":"2000-01-01T00:00:00"}' | Set-Content alta.json
Ejecutar las peticiones:
curl.exe -X POST http://localhost:7071/api/alta_usuario -H "Content-Type: application/json" -d "@alta.json"
curl.exe "http://localhost:7071/api/login?email=prueba@correo.com&password=123456"
Paso 7: Desplegar en Azure
func azure functionapp publish t8ap2021630081 --force
Paso 8: Servir el frontend
Los archivos HTML deben estar en el File Share t8rca2021630081 del Storage Account t8af2021630081, montado en la Function App en la ruta /t8pm2021630081.
Subir archivos:
$ACCESS_KEY = az storage account keys list --account-name t8af2021630081 --resource-group t8rg2021630081 --query "[0].value" -o tsv
az storage file upload-batch --account-name t8af2021630081 --account-key $ACCESS_KEY --destination t8rca2021630081 --source .\frontend --pattern "*.html"
Acceder desde el navegador:
https://t8ap2021630081.azurewebsites.net/api/ServerWeb?path=index.html
Solución de problemas comunes
Error "AllowSynchronousIO"
Asegurar que Program.cs contenga:
services.Configure<KestrelServerOptions>(options => options.AllowSynchronousIO = true);
Error "Unable to connect to any of the specified MySQL hosts"
Verificar que la cadena de conexión en Azure use SslMode=Preferred y que el firewall del servidor MySQL permita la IP de la Function App.
Error 404 en ServerWeb
Verificar que la variable de entorno ROOT esté configurada como /t8pm2021630081 y que el File Share esté montado correctamente.
Error "El artículo no existe" en compra_articulo
El frontend debe enviar id_articulo (no id_usuario) en el body de la petición. Revisar la línea del botón "Comprar" en carrito.html.
