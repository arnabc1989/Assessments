using System.Net;
using System.Text.RegularExpressions;

namespace UrlShortener.Api.Agent
{
    /// <summary>
    /// The result of evaluating a policy guardrail rule.
    /// </summary>
    public class GuardrailResult
    {
        public bool Allowed { get; init; }
        public string Rule { get; init; } = string.Empty;
        public string Reason { get; init; } = string.Empty;

        public static GuardrailResult Pass(string rule) => new() { Allowed = true, Rule = rule, Reason = "ok" };
        public static GuardrailResult Block(string rule, string reason) => new() { Allowed = false, Rule = rule, Reason = reason };
    }

    /// <summary>
    /// Implements the policy guardrails required by SPEC §4.4 / Ambiguity A4 (full depth):
    /// URL safety (blocks unsafe shortening targets), PII scanning of requirement/artifact
    /// text (compliance), and a change-control rule requiring human approval for brownfield
    /// changes to production endpoints.
    /// </summary>
    public class PolicyGuardrail
    {
        private static readonly Regex[] PiiPatterns =
        {
            new(@"\b\d{3}-\d{2}-\d{4}\b", RegexOptions.Compiled), // SSN
            new(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled), // email
            new(@"\b(?:\+?\d{1,2}[\s.-]?)?\(?\d{3}\)?[\s.-]?\d{3}[\s.-]?\d{4}\b", RegexOptions.Compiled) // phone
        };

        /// <summary>
        /// Security rule: rejects URLs that target localhost or private/reserved IP ranges,
        /// preventing the shortener from being used to mask or probe internal infrastructure.
        /// </summary>
        public GuardrailResult CheckUrlSafety(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                return GuardrailResult.Block("UrlSafety", "URL is not well-formed.");

            var host = uri.Host;
            if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase))
                return GuardrailResult.Block("UrlSafety", "Localhost targets are not allowed.");

            if (IPAddress.TryParse(host, out var ip) && IsPrivateOrReserved(ip))
                return GuardrailResult.Block("UrlSafety", $"Private/reserved IP target '{host}' is not allowed.");

            return GuardrailResult.Pass("UrlSafety");
        }

        /// <summary>
        /// Compliance rule: scans free-text (requirements, artifacts) for common PII patterns
        /// (SSN, email, phone) so they are never persisted into audit artifacts.
        /// </summary>
        public GuardrailResult ScanForPii(string text)
        {
            foreach (var pattern in PiiPatterns)
            {
                if (pattern.IsMatch(text))
                    return GuardrailResult.Block("PiiScan", "Text appears to contain personally identifiable information (PII).");
            }
            return GuardrailResult.Pass("PiiScan");
        }

        /// <summary>
        /// Change-control rule: brownfield changes that touch existing production endpoints
        /// require explicit human approval before release.
        /// </summary>
        public GuardrailResult CheckChangeControl(string scenarioType, bool touchesProductionEndpoint, bool humanApproved)
        {
            var isBrownfield = string.Equals(scenarioType, "Brownfield", StringComparison.OrdinalIgnoreCase);
            if (isBrownfield && touchesProductionEndpoint && !humanApproved)
                return GuardrailResult.Block("ChangeControl", "Brownfield change to a production endpoint requires human approval before release.");

            return GuardrailResult.Pass("ChangeControl");
        }

        private static bool IsPrivateOrReserved(IPAddress ip)
        {
            if (IPAddress.IsLoopback(ip)) return true;

            var bytes = ip.GetAddressBytes();
            if (bytes.Length != 4) return false; // IPv4 only for this check

            return bytes[0] switch
            {
                10 => true,
                127 => true,
                172 when bytes[1] >= 16 && bytes[1] <= 31 => true,
                192 when bytes[1] == 168 => true,
                169 when bytes[1] == 254 => true, // link-local
                _ => false
            };
        }
    }
}
