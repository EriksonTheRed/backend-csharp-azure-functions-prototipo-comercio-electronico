# Backend C# Azure Functions - Prototipo de Comercio Electrónico

## Descripción
Sistema de comercio electrónico con backend en C# usando Azure Functions (serverless) y frontend en HTML/JavaScript.

## Requisitos
- .NET 8.0
- Azure Functions Core Tools
- Azure CLI
- PostgreSQL o MySQL

## Estructura
- `*.cs`: Código fuente del backend
- `frontend/`: Archivos HTML del frontend
- `crear_bd_postgres.sql`: Script de base de datos

## Despliegue
1. Crear recursos en Azure (Function App, Storage Account, MySQL Flexible Server)
2. Configurar variables de entorno en la Function App
3. Ejecutar `func azure functionapp publish <nombre-app>`

## Endpoints
- `POST /api/alta_usuario`: Registro de usuario
- `GET /api/login`: Autenticación
- `POST /api/alta_articulo`: Alta de artículo
- `GET /api/consulta_articulos`: Búsqueda de artículos
- `PUT /api/compra_articulo`: Compra de artículo
- `DELETE /api/elimina_articulo_carrito_compra`: Eliminar artículo del carrito
- `DELETE /api/elimina_carrito_compra`: Vaciar carrito
- `GET /api/ServerWeb?path=<archivo>`: Servidor web estático
