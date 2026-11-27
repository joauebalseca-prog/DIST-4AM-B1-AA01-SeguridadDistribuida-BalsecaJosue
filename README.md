# AA01 – Autenticación y Seguridad Distribuida

**Instituto Superior Tecnológico Cordillera**  
**Carrera:** Desarrollo de Software  
**Asignatura:** Aplicaciones Distribuidas  
**Actividad:** AA01 – Primer Bimestre  
**Paralelo:** 4AM  
**Estudiante:** Josué Balseca

---

## 1. Descripción del proyecto

SeguridadDistribuida es un sistema de autenticación, administración de usuarios y notificaciones desarrollado mediante una arquitectura de tres microservicios independientes con ASP.NET Core Web API y .NET 10.

El sistema permite registrar usuarios, iniciar sesión mediante credenciales locales o Google, generar tokens JWT, gestionar perfiles, administrar roles y cuentas, recuperar contraseñas por correo electrónico y enviar notificaciones mediante SMTP.

Cada microservicio dispone de su propia base de datos SQL Server y se comunica con los demás mediante solicitudes HTTP y JSON.

El proyecto incorpora medidas de seguridad para impedir accesos no autorizados, proteger contraseñas, controlar sesiones y gestionar fallos de comunicación entre servicios.

## 2. Tecnologías utilizadas

- C# y .NET 10.
- ASP.NET Core Web API.
- ASP.NET Core Identity.
- Entity Framework Core.
- SQL Server LocalDB.
- SQL Server Management Studio.
- JSON Web Tokens (JWT).
- Google OpenID Connect.
- IHttpClientFactory.
- MailKit y SMTP de Gmail.
- Postman.
- Visual Studio 2022.
- GitHub.

## 3. Arquitectura del sistema

El proyecto está compuesto por tres microservicios.

| Microservicio | Responsabilidad | Puerto HTTPS | Base de datos |
|---|---|---|---|
| Auth.Api | Autenticación, registro, JWT, Google, roles y recuperación | 7168 | AuthDB |
| Usuarios.Api | Creación, consulta y actualización de perfiles | 7092 | UsuariosDB |
| Notificaciones.Api | Envío y registro de correos electrónicos | 7271 | NotificacionesDB |

### Comunicación entre servicios

**Registro de usuario:**

1. El cliente envía una solicitud a Auth.Api.
2. Auth.Api valida los datos y crea una identidad inicialmente deshabilitada.
3. Auth.Api solicita a Usuarios.Api la creación del perfil.
4. Usuarios.Api guarda el perfil en UsuariosDB.
5. Auth.Api habilita la cuenta al confirmar el perfil.
6. Auth.Api solicita a Notificaciones.Api el envío del correo de bienvenida.

**Inicio de sesión:**

1. El usuario envía sus credenciales a Auth.Api.
2. Auth.Api valida la contraseña y el estado de la cuenta.
3. Si los datos son correctos, genera un JWT firmado.
4. El cliente utiliza el JWT para acceder a los endpoints protegidos de Usuarios.Api.

**Recuperación de contraseña:**

1. El usuario solicita recuperar su contraseña.
2. Auth.Api genera un token temporal de recuperación.
3. Notificaciones.Api envía un enlace al correo registrado.
4. El usuario abre el enlace y establece una nueva contraseña.
5. Auth.Api valida el token y actualiza la contraseña mediante ASP.NET Core Identity.

## 4. Estructura del proyecto

El repositorio contiene los siguientes elementos principales:

- **Auth.Api:** controladores de autenticación, administración y recuperación, servicios JWT, modelos, DTO y acceso a AuthDB.
- **Usuarios.Api:** controlador de perfiles, modelos, DTO y acceso a UsuariosDB.
- **Notificaciones.Api:** envío de correos, historial de notificaciones y acceso a NotificacionesDB.
- **SeguridadDistribuida.slnx:** solución para abrir los proyectos en Visual Studio 2022.

Los microservicios mantienen responsabilidades separadas y utilizan bases de datos independientes.

## 5. Funcionalidades implementadas

### 5.1 Registro de usuarios

Permite crear cuentas con nombre completo, correo electrónico y contraseña.

Incluye validación de datos, confirmación de contraseña, detección de correos duplicados y asignación predeterminada del rol Cliente.

La cuenta solo se habilita cuando se confirma la creación de su perfil.

También se incorporó un mecanismo para recuperar registros que hayan quedado pendientes por problemas de comunicación con Usuarios.Api.

### 5.2 Autenticación local

Los usuarios pueden iniciar sesión mediante correo y contraseña.

Las contraseñas se gestionan mediante ASP.NET Core Identity y no se almacenan en texto plano.

Después de una autenticación válida, Auth.Api genera un JWT.

### 5.3 Autenticación con Google

El sistema incorpora un flujo real de autenticación externa mediante Google OpenID Connect.

La identidad externa se valida antes de vincularla con un usuario local. Auth.Api genera su propio JWT y utiliza los roles registrados en la aplicación.

No se vinculan automáticamente cuentas existentes basándose únicamente en la coincidencia del correo electrónico.

### 5.4 Gestión de perfiles

Cada usuario autenticado puede consultar su perfil y modificar su nombre.

El identificador se obtiene del JWT y no de un valor libre proporcionado por el cliente.

### 5.5 Administración de usuarios

El rol Administrador puede listar usuarios, gestionar roles y habilitar o deshabilitar cuentas.

Los usuarios Cliente no pueden acceder a las operaciones administrativas.

También se incorporaron controles para proteger al último administrador activo.

### 5.6 Recuperación y cambio de contraseña

La recuperación utiliza un enlace enviado mediante correo electrónico real.

Los tokens de recuperación tienen una vigencia configurada de 15 minutos y dejan de ser válidos después de utilizarse correctamente.

El sistema también permite cambiar la contraseña desde una sesión autenticada, siempre que se proporcione la contraseña actual.

### 5.7 Notificaciones por correo

Notificaciones.Api utiliza SMTP para realizar envíos reales.

Los intentos de envío se registran en NotificacionesDB, incluyendo el destinatario, tipo de correo, estado, fecha y posibles errores.

Las solicitudes internas están protegidas mediante una clave de servicio.

## 6. Endpoints principales

### Auth.Api

URL base: `https://localhost:7168`

| Método | Endpoint | Descripción |
|---|---|---|
| POST | `/api/auth/registro` | Registrar un Cliente |
| POST | `/api/auth/login` | Autenticación local |
| GET | `/api/auth/google` | Iniciar autenticación con Google |
| GET | `/api/auth/google/callback` | Procesar respuesta de Google |
| GET | `/api/auth/mi-informacion` | Consultar información del JWT |
| GET | `/api/auth/admin/prueba` | Comprobar acceso administrativo |
| GET | `/api/administracion/usuarios` | Listar usuarios |
| PUT | `/api/administracion/cambiar-rol` | Cambiar rol |
| PUT | `/api/administracion/cambiar-estado` | Habilitar o deshabilitar cuenta |
| POST | `/api/recuperacion/solicitar` | Solicitar recuperación |
| POST | `/api/recuperacion/restablecer` | Restablecer contraseña |
| POST | `/api/cuenta/cambiar-password` | Cambiar contraseña autenticada |

### Usuarios.Api

URL base: `https://localhost:7092`

| Método | Endpoint | Descripción |
|---|---|---|
| POST | `/api/perfiles` | Crear perfil mediante llamada interna |
| GET | `/api/perfiles/mi-perfil` | Consultar perfil propio |
| PUT | `/api/perfiles/mi-perfil` | Actualizar perfil propio |

### Notificaciones.Api

URL base: `https://localhost:7271`

| Método | Endpoint | Descripción |
|---|---|---|
| POST | `/api/notificaciones/enviar` | Enviar y registrar un correo |

## 7. Ejemplos de solicitudes JSON

### Registro de usuario

**POST:** `/api/auth/registro`

```json
{
  "nombreCompleto": "Usuario Ejemplo",
  "correo": "usuario@example.com",
  "password": "EjemploSeguro#2026",
  "confirmarPassword": "EjemploSeguro#2026"
}
```

Respuesta esperada: `201 Created`.

### Inicio de sesión

**POST:** `/api/auth/login`

```json
{
  "correo": "usuario@example.com",
  "password": "EjemploSeguro#2026"
}
```

Respuesta esperada: `200 OK`, con un JWT firmado.

### Actualización del perfil

**PUT:** `/api/perfiles/mi-perfil`

Requiere JWT Bearer.

```json
{
  "nombreCompleto": "Usuario Actualizado"
}
```

Respuesta esperada: `200 OK`.

### Cambio de estado de cuenta

**PUT:** `/api/administracion/cambiar-estado`

Requiere rol Administrador.

```json
{
  "usuarioId": "ID_DEL_USUARIO",
  "estaHabilitado": false
}
```

Respuesta esperada: `200 OK`, cuando la operación está autorizada y es válida.

### Solicitud de recuperación

**POST:** `/api/recuperacion/solicitar`

```json
{
  "correo": "usuario@example.com"
}
```

La respuesta es genérica para no revelar si la cuenta existe.

### Envío de notificación

**POST:** `/api/notificaciones/enviar`

Requiere encabezado interno `X-Service-Key`.

```json
{
  "destinatario": "destinatario@example.com",
  "tipoCorreo": "Prueba",
  "asunto": "Correo de prueba",
  "mensaje": "Mensaje de ejemplo."
}
```

El endpoint no permite envíos anónimos sin autorización interna.

## 8. Seguridad implementada

El proyecto utiliza distintas medidas de protección:

- Hash de contraseñas con ASP.NET Core Identity.
- Autenticación mediante JWT firmados.
- Validación de emisor, audiencia, firma y fecha de expiración.
- Duración normal del JWT de 60 minutos.
- Comprobación del estado actual de la cuenta.
- Control de acceso mediante roles.
- Bloqueo temporal después de intentos fallidos.
- Protección frente a JWT manipulados o vencidos.
- Invalidación de sesiones tras determinados cambios de seguridad.
- Tokens de recuperación temporales y de un solo uso.
- Restricciones de acceso a perfiles propios.
- Clave interna `X-Service-Key` para operaciones entre microservicios.
- Respuestas controladas cuando una dependencia no está disponible.
- Manejo de tiempos máximos de espera mediante IHttpClientFactory.

Los secretos y credenciales deben almacenarse en **User Secrets o variables de entorno**, no en el repositorio.

## 9. Instalación y ejecución

### Requisitos

- Visual Studio 2022 con soporte para .NET 10.
- SDK de .NET 10.
- SQL Server LocalDB.
- Entity Framework Core y herramientas para migraciones.
- Conexión a Internet para las funciones de Google y SMTP.
- Credenciales de desarrollo configuradas localmente.

### Procedimiento

1. Clonar o descargar este repositorio.
2. Abrir `SeguridadDistribuida.slnx` en Visual Studio 2022.
3. Restaurar las dependencias NuGet.
4. Revisar las cadenas de conexión locales de cada microservicio.
5. Configurar los secretos de desarrollo mediante **Administrar secretos de usuario**.
6. Aplicar las migraciones correspondientes a AuthDB, UsuariosDB y NotificacionesDB.
7. Configurar los tres proyectos como proyectos de inicio.
8. Ejecutar la solución.
9. Utilizar Postman para realizar las pruebas.

Las bases de datos y los secretos deben configurarse individualmente en cada equipo.

### Configuración de secretos

Según el servicio correspondiente, se requieren parámetros de configuración como:

- Clave de firma JWT.
- Emisor y audiencia JWT.
- Duración del token.
- Clave de comunicación entre microservicios.
- Credenciales de Google OAuth.
- Configuración SMTP.
- Cadenas de conexión que requieran credenciales.

Los nombres exactos de las claves deben coincidir con los utilizados en el código de cada API.

**No deben copiarse credenciales reales al repositorio.**

## 10. Pruebas de funcionamiento

Se realizaron pruebas mediante Postman, navegador y SQL Server Management Studio.

Los resultados principales se resumen a continuación.

| N.º | Caso de prueba | Resultado |
|---|---|---|
| 1 | Registrar Cliente válido | Correcto |
| 2 | Rechazar duplicados o datos inválidos | 409 / 400 |
| 3 | Login correcto, incorrecto y bloqueo | 200 / 401 |
| 4 | Consultar perfil sin JWT o con JWT vencido | 401 |
| 5 | Cliente intenta acceder a ruta administrativa | 403 |
| 6 | Administrador gestiona roles y estados | Pruebas principales correctas |
| 7 | Autenticación real mediante Google | Funcional |
| 8 | Rechazo de autenticación externa inválida | Callback sin identidad rechazado; evidencia de token Google manipulado pendiente |
| 9 | Solicitar recuperación mediante correo real | Correo recibido |
| 10 | Restablecer contraseña con token válido | Correcto |
| 11 | Token vencido, modificado o reutilizado | Rechazado |
| 12 | Caída de Usuarios.Api durante registro | 503 y cuenta pendiente |
| 13 | Caída de Notificaciones.Api durante recuperación | Respuesta genérica 200 |
| 14 | Latencia superior al timeout | 503 controlado |
| 15 | Notificaciones.Api sin autorización | 401 |
| 16 | Contraseña actual incorrecta al cambiarla | 400; sin cambio efectivo |

Se comprobaron además los JWT manipulados y vencidos en Auth.Api y Usuarios.Api.

### Recuperación de registros incompletos

Durante las pruebas de disponibilidad se detectó un problema: cuando Usuarios.Api no respondía, podía permanecer una identidad deshabilitada sin perfil y un reintento normal devolvía 409.

Se incorporó una corrección que permite reintentar registros pendientes de forma controlada.

Después de la corrección se comprobó la recuperación del usuario, la creación del perfil y el inicio de sesión correcto.

### Simulación de timeout

El cliente HTTP de Auth.Api hacia Usuarios.Api tiene un tiempo máximo de espera de cinco segundos.

Se realizó una simulación temporal de siete segundos de latencia.

Auth.Api devolvió una respuesta de error controlada, sin completar el registro.

La simulación fue retirada del código y el funcionamiento normal fue restaurado.

## 11. Códigos HTTP utilizados

| Código | Significado |
|---|---|
| 200 OK | Operación exitosa |
| 201 Created | Recurso creado |
| 400 Bad Request | Datos inválidos |
| 401 Unauthorized | Autenticación inválida o ausente |
| 403 Forbidden | Sin permisos suficientes |
| 409 Conflict | Conflicto con un recurso existente |
| 503 Service Unavailable | Dependencia no disponible o timeout controlado |

## 12. Colección de Postman

El proyecto dispone de una colección de Postman para comprobar los endpoints de los tres microservicios.

Incluye ejemplos de registro, autenticación, perfiles, administración, recuperación de contraseña y notificaciones.

Se utiliza también un entorno de ejemplo con las URLs locales y variables de autenticación.

**Los JWT, contraseñas y claves de servicio deben configurarse localmente.** No se incluyen credenciales reales en los archivos compartidos.

## 13. Manejo de errores y disponibilidad

Se verificó el comportamiento del sistema cuando Usuarios.Api y Notificaciones.Api dejan de responder.

Cuando Usuarios.Api está fuera de servicio, Auth.Api no completa exitosamente el registro y mantiene protegida la cuenta pendiente.

Cuando Notificaciones.Api no responde durante una recuperación, Auth.Api mantiene una respuesta genérica sin divulgar el token de restablecimiento.

Los errores por timeout se manejan sin exponer detalles internos del servidor.

## 14. Consideraciones de seguridad

Este proyecto fue desarrollado para fines académicos y se ejecuta en un entorno local.

Los valores y cuentas de ejemplo son ficticios.

Para utilizar el sistema en otro equipo se deben configurar las bases de datos, certificados de desarrollo, credenciales externas y secretos necesarios.

No deben subirse archivos generados como `bin`, `obj`, `.vs`, configuraciones de usuario o credenciales privadas.

## 15. Referencias

- Microsoft Learn – ASP.NET Core Identity: https://learn.microsoft.com/aspnet/core/security/authentication/identity
- Microsoft Learn – JWT Bearer Authentication: https://learn.microsoft.com/aspnet/core/security/authentication/configure-jwt-bearer-authentication
- Microsoft Learn – IHttpClientFactory: https://learn.microsoft.com/aspnet/core/fundamentals/http-requests
- Google Identity – OpenID Connect: https://developers.google.com/identity/openid-connect/openid-connect
- Microsoft Learn – Inicio de sesión con Google: https://learn.microsoft.com/aspnet/core/security/authentication/social/google-logins
- Documentación oficial de Postman: https://learning.postman.com/docs/

---

## Autor

**Josué Balseca**  
Carrera de Desarrollo de Software  
Instituto Superior Tecnológico Cordillera  
Paralelo 4AM

**Proyecto académico AA01 – Autenticación y Seguridad Distribuida**
