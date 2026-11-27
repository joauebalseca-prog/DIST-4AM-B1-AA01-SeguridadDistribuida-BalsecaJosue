
# Diagrama de Arquitectura – SeguridadDistribuida

## Arquitectura de microservicios

El sistema está desarrollado con ASP.NET Core Web API
y utiliza tres microservicios independientes.

```mermaid
flowchart TD
    C["Cliente / Postman / Navegador"]
    G["Google OpenID Connect"]
    A["Auth.Api - Puerto 7168"]
    U["Usuarios.Api - Puerto 7092"]
    N["Notificaciones.Api - Puerto 7271"]
    DB1[("AuthDB")]
    DB2[("UsuariosDB")]
    DB3[("NotificacionesDB")]
    M["Gmail SMTP"]

    C -->|"Registro, Login y Recuperación"| A
    C -->|"Consulta y edición con JWT"| U

    A <-->|"Autenticación Google"| G
    A -->|"HTTP JSON + X-Service-Key"| U
    A -->|"HTTP JSON + X-Service-Key"| N
    U -->|"Verificación del JWT"| A

    A --> DB1
    U --> DB2
    N --> DB3

    N -->|"Envío de correos"| M
```

## Responsabilidades

**Auth.Api:** registro de usuarios, autenticación local,
Google OpenID Connect, emisión de JWT, administración
de roles y recuperación de contraseñas.

**Usuarios.Api:** creación, consulta y actualización
del perfil del usuario autenticado.

**Notificaciones.Api:** envío real de correos mediante
SMTP y registro del resultado.

## Seguridad y comunicación

- Cada microservicio tiene una base de datos independiente.
- Las llamadas internas utilizan HTTP/JSON.
- Las operaciones internas requieren X-Service-Key.
- Los endpoints protegidos utilizan JWT Bearer.
- Usuarios.Api comprueba la vigencia del JWT mediante Auth.Api.
- Los secretos se configuran localmente mediante User Secrets.
