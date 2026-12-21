using System;
using System.Collections.Specialized;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace CalamityLauncher
{
    internal sealed class LoginException : Exception
    {
        public LoginException(string message) : base(message) { }
        public LoginException(string message, Exception inner) : base(message, inner) { }
    }

    /// <summary>
    /// Signs in through a Meteor-style web login page and returns the session id it issues.
    /// The page is sent the form fields "username", "password" and "login". Two answers are
    /// understood: a redirect script to ffxiv://login_success?sessionId=... (login.php) and an
    /// &lt;x-sqexauth sid="..."&gt; tag (login/index.php).
    /// </summary>
    internal static class LoginClient
    {
        private static readonly Regex SessionInUrl = new Regex(@"ffxiv://login_success\?sessionId=([0-9A-Fa-f]{56})(?![0-9A-Fa-f])", RegexOptions.Compiled);
        private static readonly Regex SessionInTag = new Regex(@"<x-sqexauth\s[^>]*\bsid\s*=\s*""([0-9A-Fa-f]{56})""", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex ErrorText = new Regex(@"class\s*=\s*""?(?:errorMessage|errorText)""?\s*>(.*?)<", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline);

        /// <summary>
        /// The server part (host and port, lower case) of a login page that would receive the
        /// password unencrypted on its way across a network: an http:// address whose host is not
        /// this PC. Null for https://, for this PC (localhost, 127.x.x.x, ::1) and for addresses that
        /// are not valid. The launcher asks once per server before sending a password to one.
        /// </summary>
        public static string PlainHttpServer(string loginUrl)
        {
            Uri uri;
            if (!Uri.TryCreate((loginUrl ?? "").Trim(), UriKind.Absolute, out uri)) return null;
            if (uri.Scheme != Uri.UriSchemeHttp || uri.IsLoopback) return null;
            string host = uri.Host;
            IPAddress address;
            // .NET Framework writes IPv6 hosts out in full; show them in their usual short form.
            if (uri.HostNameType == UriHostNameType.IPv6 && IPAddress.TryParse(uri.DnsSafeHost, out address))
                host = "[" + address + "]";
            return (uri.IsDefaultPort ? host : host + ":" + uri.Port).ToLowerInvariant();
        }

        public static string Login(string loginUrl, string username, string password)
        {
            Uri uri;
            if (!Uri.TryCreate(loginUrl, UriKind.Absolute, out uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new LoginException("The login page address is not a valid http:// or https:// address.");
            }

            string html;
            try
            {
                // .NET Framework 4.7.2 only negotiates TLS 1.2 by default when the OS says so.
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                using (TimeoutWebClient client = new TimeoutWebClient())
                {
                    client.Encoding = Encoding.UTF8;
                    client.Headers[HttpRequestHeader.UserAgent] = "CalamityLauncher";
                    NameValueCollection form = new NameValueCollection();
                    form["username"] = username;
                    form["password"] = password;
                    form["login"] = "";
                    html = Encoding.UTF8.GetString(client.UploadValues(uri, "POST", form));
                }
            }
            catch (WebException e)
            {
                HttpWebResponse response = e.Response as HttpWebResponse;
                if (response != null)
                {
                    throw new LoginException("The login page answered with an error (HTTP " + (int)response.StatusCode + "). Check the login page address.", e);
                }
                throw new LoginException("Could not reach the login page: " + e.Message, e);
            }

            string sessionId = ExtractSessionId(html);
            if (sessionId != null) return sessionId;

            string error = ExtractError(html);
            if (error != null) throw new LoginException(error);
            throw new LoginException("The page answered, but it did not return a session id. Check that the address points at the server's login page.");
        }

        internal static string ExtractSessionId(string html)
        {
            Match m = SessionInUrl.Match(html);
            if (!m.Success) m = SessionInTag.Match(html);
            return m.Success ? m.Groups[1].Value : null;
        }

        internal static string ExtractError(string html)
        {
            foreach (Match m in ErrorText.Matches(html))
            {
                string text = WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, @"\s+", " ")).Trim();
                if (text.Length > 0) return text;
            }
            return null;
        }

        private sealed class TimeoutWebClient : WebClient
        {
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest request = base.GetWebRequest(address);
                request.Timeout = 15000;
                return request;
            }
        }
    }
}
