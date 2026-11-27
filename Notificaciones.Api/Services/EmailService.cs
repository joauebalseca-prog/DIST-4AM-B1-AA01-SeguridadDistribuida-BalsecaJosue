
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Notificaciones.Api.Services
{
    public class EmailService
    {
        private readonly IConfiguration _configuration;

        public EmailService(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        // ==========================================
        // ENVIAR CORREOS ELECTRÓNICOS CON SMTP
        // ==========================================

        public async Task EnviarCorreoAsync(
            string destinatario,
            string asunto,
            string mensaje)
        {
            // ==========================================
            // 1. OBTENER CONFIGURACIÓN SMTP
            // ==========================================

            string host = _configuration["Smtp:Host"]
                ?? throw new InvalidOperationException(
                    "No se configuró Smtp:Host.");

            int puerto = _configuration.GetValue<int>(
                "Smtp:Port");

            string usuario = _configuration["Smtp:Username"]
                ?? throw new InvalidOperationException(
                    "No se configuró Smtp:Username.");

            string password = _configuration["Smtp:Password"]
                ?? throw new InvalidOperationException(
                    "No se configuró Smtp:Password.");

            string remitente = _configuration["Smtp:FromEmail"]
                ?? throw new InvalidOperationException(
                    "No se configuró Smtp:FromEmail.");

            string nombreRemitente =
                _configuration["Smtp:FromName"]
                ?? "AA01 Seguridad Distribuida";

            bool habilitarSsl = _configuration.GetValue<bool>(
                "Smtp:EnableSsl");

            // ==========================================
            // 2. VALIDAR CONFIGURACIÓN
            // ==========================================

            if (!habilitarSsl || puerto != 587)
            {
                throw new InvalidOperationException(
                    "SMTP debe utilizar TLS con el puerto 587.");
            }

            // ==========================================
            // 3. PREPARAR MENSAJE
            // ==========================================

            var correo = new MimeMessage();

            correo.From.Add(
                new MailboxAddress(
                    nombreRemitente,
                    remitente));

            correo.To.Add(
                MailboxAddress.Parse(destinatario));

            correo.Subject = asunto;

            correo.Body = new TextPart("plain")
            {
                Text = mensaje
            };

            // ==========================================
            // 4. CONECTAR CON GMAIL SMTP
            // ==========================================

            using var smtp = new SmtpClient();

            await smtp.ConnectAsync(
                host,
                puerto,
                SecureSocketOptions.StartTls);

            // ==========================================
            // 5. AUTENTICACIÓN SMTP
            // ==========================================

            await smtp.AuthenticateAsync(
                usuario,
                password);

            // ==========================================
            // 6. ENVIAR CORREO
            // ==========================================

            await smtp.SendAsync(
                new MailKit.SendRequest(correo));

            // ==========================================
            // 7. CERRAR CONEXIÓN
            // ==========================================

            await smtp.DisconnectAsync(true);
        }
    }
}
