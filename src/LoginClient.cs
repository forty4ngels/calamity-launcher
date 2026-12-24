using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace ZodiarkLauncher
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
        private const int TimeoutMilliseconds = 15000;
        private const int MaxPageBytes = 1 << 20;

        // A page made for it can keep a search busy for minutes, so each search has a time limit.
        private static readonly TimeSpan SearchLimit = TimeSpan.FromSeconds(2);
        private static readonly Regex SessionInUrl = new Regex(@"ffxiv://login_success\?sessionId=([0-9A-Fa-f]{56})(?![0-9A-Fa-f])", RegexOptions.Compiled, SearchLimit);
        private static readonly Regex SessionInTag = new Regex(@"<x-sqexauth\s[^>]*\bsid\s*=\s*""([0-9A-Fa-f]{56})""", RegexOptions.Compiled | RegexOptions.IgnoreCase, SearchLimit);
        private static readonly Regex ErrorText = new Regex(@"class\s*=\s*""?(?:errorMessage|errorText)""?\s*>(.*?)<", RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Singleline, SearchLimit);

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

            string form = "username=" + WebUtility.UrlEncode(username) + "&password=" + WebUtility.UrlEncode(password) + "&login=";
            string html = Fetch(uri, Encoding.ASCII.GetBytes(form));
            try
            {
                string sessionId = ExtractSessionId(html);
                if (sessionId != null) return sessionId;

                string error = ExtractError(html);
                if (error != null) throw new LoginException(error);
            }
            catch (RegexMatchTimeoutException e)
            {
                throw new LoginException("The page answered with something that is not a login page. Check the login page address.", e);
            }

            // A server in trouble answers with one bare line, such as "Error while connecting to the database".
            string plain = html.Trim().Trim('\uFEFF');
            if (Regex.IsMatch(plain, @"^[^<\p{Cc}\uFFFD]{1,200}$")) throw new LoginException("The server answered: " + plain);
            throw new LoginException("The page answered, but it did not return a session id. Check that the address points at the server's login page.");
        }

        /// <summary>
        /// Sends the form and returns the page. Redirects are never followed by .NET itself, which would
        /// hand the password on to any address (HTTP 307); see FollowRedirect for the ones that are.
        /// </summary>
        private static string Fetch(Uri uri, byte[] form)
        {
            // .NET Framework 4.7.2 only negotiates TLS 1.2 by default when the OS says so.
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

            for (int redirects = 0; ; redirects++)
            {
                HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
                request.AllowAutoRedirect = false;
                request.UserAgent = "ZodiarkLauncher";
                request.Timeout = TimeoutMilliseconds;
                request.ReadWriteTimeout = TimeoutMilliseconds;

                // The two limits above start again with every piece of the answer; this one is for all of it.
                bool tooSlow = false;
                using (new Timer(delegate { tooSlow = true; request.Abort(); }, null, 2 * TimeoutMilliseconds, Timeout.Infinite))
                {
                    try
                    {
                        if (form != null)
                        {
                            request.Method = "POST";
                            request.ContentType = "application/x-www-form-urlencoded";
                            request.ContentLength = form.Length;
                            using (Stream body = request.GetRequestStream()) body.Write(form, 0, form.Length);
                        }
                        using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                        {
                            int status = (int)response.StatusCode;
                            if (status < 300 || status > 399) return ReadPage(response);

                            bool sendAgain;
                            Uri target = FollowRedirect(uri, status, response.Headers[HttpResponseHeader.Location], out sendAgain);
                            if (redirects == 5) throw new LoginException("The login page keeps redirecting to other addresses. Tell the server's owner.");
                            uri = target;
                            if (!sendAgain) form = null;
                        }
                    }
                    catch (WebException e)
                    {
                        using (HttpWebResponse response = e.Response as HttpWebResponse)
                        {
                            if (response != null) throw new LoginException(StatusMessage((int)response.StatusCode), e);
                        }
                        if (tooSlow || e.Status == WebExceptionStatus.Timeout) throw new LoginException("Could not reach the login page: it took too long to answer.", e);
                        throw new LoginException("Could not reach the login page: " + e.Message, e);
                    }
                    catch (IOException e)
                    {
                        throw new LoginException(tooSlow ? "Could not reach the login page: it took too long to answer." : "The login page stopped answering: " + e.Message, e);
                    }
                }
            }
        }

        private static string ReadPage(HttpWebResponse response)
        {
            using (Stream stream = response.GetResponseStream())
            using (MemoryStream page = new MemoryStream())
            {
                byte[] buffer = new byte[16384];
                int read;
                while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
                {
                    page.Write(buffer, 0, read);
                    if (page.Length > MaxPageBytes) throw new LoginException("The page answered with far more than a login page. Check the login page address.");
                }
                return Encoding.UTF8.GetString(page.ToArray());
            }
        }

        /// <summary>
        /// Where a redirect leads, if it may be followed: only to the same server, over the same
        /// connection or from http:// to https://. Everything else stops with the new address, so the
        /// password goes only where the user can see it going. sendAgain says whether the form is sent
        /// to the new address too; otherwise the page is only read (the usual answer after a form).
        /// </summary>
        internal static Uri FollowRedirect(Uri from, int status, string location, out bool sendAgain)
        {
            sendAgain = false;
            Uri target;
            if (string.IsNullOrWhiteSpace(location) || !Uri.TryCreate(from, location, out target))
                throw new LoginException("The login page redirects, but not to a usable address (HTTP " + status + "). Tell the server's owner.");

            bool sameServer = string.Equals(from.DnsSafeHost, target.DnsSafeHost, StringComparison.OrdinalIgnoreCase);
            bool same = target.Scheme == from.Scheme && target.Port == from.Port;
            bool secured = from.Scheme == Uri.UriSchemeHttp && target.Scheme == Uri.UriSchemeHttps;
            if (!sameServer || !(same || secured) || (status != 301 && status != 302 && status != 303 && status != 307 && status != 308))
                throw new LoginException("The login page has moved to " + Shorten(target.GetLeftPart(UriPartial.Path))
                    + ". Your password was not sent there. If you trust that address, enter it as the login page under Advanced settings.");

            sendAgain = status != 303 && (status != 302 || secured);
            return target;
        }

        private static string StatusMessage(int status)
        {
            string text = "The login page answered with an error (HTTP " + status + "). ";
            if (status == 403) return text + "The web server refuses this PC; it may allow only its own. Tell the server's owner.";
            if (status == 404) return text + "There is no such page. Check the login page address under Advanced settings.";
            if (status >= 500) return text + "The server has a problem. Tell the server's owner, or try again later.";
            return text + "Check the login page address.";
        }

        /// <summary>Text from a server, short enough for the window.</summary>
        private static string Shorten(string text)
        {
            return text.Length <= 300 ? text : text.Substring(0, 300) + "...";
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
                if (text.Length > 0) return Shorten(text);
            }
            return null;
        }
    }
}
