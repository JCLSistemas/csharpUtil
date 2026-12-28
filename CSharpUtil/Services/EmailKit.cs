using CSharpUtil.Validation;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Authentication;
using System.Text.RegularExpressions;

namespace CSharpUtil.Services
{
    public class EmailKit
    {
        private static readonly Regex HtmlTagRegex = new Regex(
            @"<\s*(html|body|p|br|div|table|tr|td|span|a|b|strong|i|em|h[1-6]|ul|ol|li)\b[^>]*>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex HtmlBlockBreakRegex = new Regex(
            @"<\s*br\s*/?\s*>|</\s*(p|div|tr|li|h[1-6])\s*>",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex AnyHtmlTagRegex = new Regex(
            @"<[^>]+>",
            RegexOptions.Compiled);

        internal static IEnumerable<string> ParseAddresses(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
                return Enumerable.Empty<string>();

            var separators = new[] { ';', ',' };
            return email.Split(separators, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim())
                .Where(s => !string.IsNullOrWhiteSpace(s));
        }

        internal static SecureSocketOptions ResolveSocketOptions(int port, int enableSsl)
        {
            if (enableSsl == 1)
            {
                return port == 465
                    ? SecureSocketOptions.SslOnConnect
                    : SecureSocketOptions.StartTls;
            }

            return SecureSocketOptions.StartTlsWhenAvailable;
        }

        internal static SslProtocols ResolveSslProtocols()
        {
            // Native Clarion 5.5 hosts load CLR v4 without *.exe.config (4.0 quirk),
            // where SslProtocols.None throws ArgumentException in SslState.ValidateCreateContext.
            // Explicitly use TLS 1.2 for compatibility with modern SMTP servers and Windows/.NET 4.5-4.8.
            return SslProtocols.Tls12;
        }

        internal static string FormatExceptionMessage(Exception ex)
        {
            if (ex == null)
                return string.Empty;

            string primary = ExtractSingleLineMessage(ex.Message, firstNonEmptyLineOnly: true);

            Exception innermost = ex;
            while (innermost.InnerException != null)
            {
                innermost = innermost.InnerException;
            }

            if (ReferenceEquals(innermost, ex))
                return primary;

            string inner = ExtractSingleLineMessage(innermost.Message, firstNonEmptyLineOnly: false);
            if (string.IsNullOrWhiteSpace(inner) ||
                (!string.IsNullOrEmpty(primary) && primary.IndexOf(inner, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                return primary;
            }

            return string.IsNullOrEmpty(primary) ? inner : $"{primary} ({inner})";
        }

        private static string ExtractSingleLineMessage(string message, bool firstNonEmptyLineOnly)
        {
            if (string.IsNullOrWhiteSpace(message))
                return string.Empty;

            string source = message;
            if (firstNonEmptyLineOnly)
            {
                var lines = message.Split(new[] { "\r\n", "\n", "\r" }, StringSplitOptions.None);
                source = lines.FirstOrDefault(l => !string.IsNullOrWhiteSpace(l)) ?? string.Empty;
            }

            return Regex.Replace(source, @"\s+", " ").Trim();
        }

        internal static void PopulateBody(BodyBuilder bodyBuilder, string body)
        {
            string rawBody = (body ?? string.Empty).Trim();

            if (HtmlTagRegex.IsMatch(rawBody))
            {
                bodyBuilder.HtmlBody = rawBody;
                bodyBuilder.TextBody = ConvertHtmlToPlainText(rawBody);
            }
            else
            {
                bodyBuilder.TextBody = rawBody;
                bodyBuilder.HtmlBody = WebUtility.HtmlEncode(rawBody)
                    .Replace("\r\n", "<br/>")
                    .Replace("\n", "<br/>");
            }
        }

        private static string ConvertHtmlToPlainText(string html)
        {
            if (string.IsNullOrEmpty(html))
                return string.Empty;

            string withBreaks = HtmlBlockBreakRegex.Replace(html, "\r\n");
            string stripped = AnyHtmlTagRegex.Replace(withBreaks, string.Empty);
            return WebUtility.HtmlDecode(stripped).Trim();
        }

        public bool Send(string fromName, string from, string to, string cc, string co, string subject, string body,
                         string attachments, string user, string password, string smtpHost,
                         int port, int autentication, int enableSsl, int useDefaultCredentials)
        {
            return SendInternal(
                nameof(Send),
                fromName, from, to, cc, co, subject, body, attachments,
                user, password, smtpHost, port, autentication, enableSsl, useOAuth2: false);
        }

        public bool SendOAuth2(string fromName, string from, string to, string cc, string co, string subject, string body,
                               string attachments, string user, string accessToken, string smtpHost,
                               int port, int enableSsl)
        {
            return SendInternal(
                nameof(SendOAuth2),
                fromName, from, to, cc, co, subject, body, attachments,
                user, accessToken, smtpHost, port, autentication: 1, enableSsl: enableSsl, useOAuth2: true);
        }

        private bool SendInternal(string methodName, string fromName, string from, string to, string cc, string co,
                                  string subject, string body, string attachments, string user, string secret,
                                  string smtpHost, int port, int autentication, int enableSsl, bool useOAuth2)
        {
            string safeFrom = (from ?? string.Empty).Trim();
            string safeFromName = (fromName ?? string.Empty).Trim();
            string safeHost = (smtpHost ?? string.Empty).Trim();
            string safeUser = (user ?? string.Empty).Trim();
            string safeSecret = (secret ?? string.Empty).Trim();
            MimeMessage message = null;
            SecureSocketOptions socketOptions = ResolveSocketOptions(port, enableSsl);

            try
            {
                if (string.IsNullOrWhiteSpace(safeFrom))
                {
                    UiNotifier.RecordError($"EmailKit.{methodName}: remetente (from) não informado.");
                    return false;
                }

                if (string.IsNullOrWhiteSpace(safeHost))
                {
                    UiNotifier.RecordError($"EmailKit.{methodName}: servidor SMTP (smtpHost) não informado.");
                    return false;
                }

                if (port <= 0)
                {
                    UiNotifier.RecordError($"EmailKit.{methodName}: porta SMTP inválida ({port}).");
                    return false;
                }

                if (useOAuth2)
                {
                    if (string.IsNullOrWhiteSpace(safeUser) || string.IsNullOrWhiteSpace(safeSecret))
                    {
                        UiNotifier.RecordError($"EmailKit.{methodName}: usuário ou token OAuth2 não informados para autenticação XOAUTH2.");
                        return false;
                    }
                }
                else if (autentication == 1 && (string.IsNullOrWhiteSpace(safeUser) || string.IsNullOrWhiteSpace(safeSecret)))
                {
                    UiNotifier.RecordError($"EmailKit.{methodName}: usuário ou senha SMTP não informados para autenticação.");
                    return false;
                }

                message = new MimeMessage();
                message.From.Add(new MailboxAddress(safeFromName, safeFrom));
                ToEmailAdd(message, to);
                CcEmailAdd(message, cc);
                CoEmailAdd(message, co);

                if (message.To.Count + message.Cc.Count + message.Bcc.Count == 0)
                {
                    UiNotifier.RecordError($"EmailKit.{methodName}: nenhum destinatário informado (to/cc/co).");
                    return false;
                }

                message.Subject = (subject ?? string.Empty).Trim();

                var bodyBuilder = new BodyBuilder();
                if (!string.IsNullOrWhiteSpace(attachments))
                {
                    var separators = new[] { ';', ',' };
                    foreach (var attachment in attachments.Split(separators, StringSplitOptions.RemoveEmptyEntries))
                    {
                        var trimmedAttachment = attachment.Trim();
                        if (string.IsNullOrWhiteSpace(trimmedAttachment) || !DosFiles.FileExists(trimmedAttachment))
                        {
                            continue;
                        }

                        bodyBuilder.Attachments.Add(trimmedAttachment);
                    }
                }

                //************************************************************//
                // IMPORTANTE                                                 //
                // O corpo do e-mail deve ser atribuido depois dos anexos     //
                // senão os anexos não são enviados junto ao e-mail           //
                //************************************************************//
                PopulateBody(bodyBuilder, body);
                message.Body = bodyBuilder.ToMessageBody();

                using (var smtpClient = new SmtpClient())
                {
                    smtpClient.Timeout = 30000;
                    smtpClient.SslProtocols = ResolveSslProtocols();
                    smtpClient.Connect(safeHost, port, socketOptions);
                    if (useOAuth2)
                    {
                        var oauth2 = new SaslMechanismOAuth2(safeUser, safeSecret);
                        smtpClient.Authenticate(oauth2);
                    }
                    else if (autentication == 1)
                    {
                        smtpClient.Authenticate(safeUser, safeSecret);
                    }
                    smtpClient.Send(message);
                    smtpClient.Disconnect(true);
                }

                return true;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"EmailKit.{methodName} erro (host={safeHost}, port={port}, ssl={enableSsl}, socket={socketOptions}): {FormatExceptionMessage(ex)}", ex);
                return false;
            }
            finally
            {
                (message as IDisposable)?.Dispose();
            }
        }

        private void ToEmailAdd(MimeMessage message, string email)
        {
            foreach (var sTo in ParseAddresses(email))
                message.To.Add(MailboxAddress.Parse(sTo));
        }

        private void CcEmailAdd(MimeMessage message, string email)
        {
            foreach (var sCc in ParseAddresses(email))
                message.Cc.Add(MailboxAddress.Parse(sCc));
        }

        private void CoEmailAdd(MimeMessage message, string email)
        {
            foreach (var sCo in ParseAddresses(email))
                message.Bcc.Add(MailboxAddress.Parse(sCo));
        }
    }
}
