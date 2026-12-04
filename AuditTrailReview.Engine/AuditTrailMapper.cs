using AuditTrailReview.Model;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AuditTrailReview.Engine
{
    /// <summary>
    /// Provides utilities for mapping CSV rows to AuditTrailInfo objects.
    /// </summary>
    public static class AuditTrailMapper
    {
        private static readonly string[] UserIDKeywords =
        {
            "user id",
            "user_id",
            "username",
            "user name", // GxPAuditTrailReview standard
            "full name",
            "fullname",
            "operator", // common LIMS terminology
            "performed by", // common eQMS/CSV terminology
            "login",
            "performedby",
            "modified by",
            "modifiedby",
            "changed by",
            "changedby",
            "executed by",
            "executedby",
            "User"
        };

        private static readonly string[] OperationKeywords =
        {
            "operation", // generic fallback
            "action", // generic fallback
            "action type", // common eQMS/CSV terminology
            "event",
            "activity",
            "transaction",
            "change type", "changetype",
            "audit type",  "audittype"
        };

        private static readonly string[] DateTimeKeywords =
        {
            "date",                   
            "time",
            "timestamp_utc",
            "timestamp",
            "event timestamp",
            "EventTime",
            "created at",
            "createdat",
            "recorded at",
            "recordedat",
            "logged at",
            "loggedat",
            "Date/Time"
        };

        private static readonly string[] UniqueIdentifierKeywords =
        {
            "eventID",
            "event ID",
            "object id",
            "AuditID",
            "Record ID",
            "AuditEntryID",
            "AuditTrailEntryID",
            "AuditTrailID",
            "AuditRecordID",
            "record no",
            "recordno",
            "seq no",
            "seqno",       
            "ref no",
            "refno"  ,
            "logID",
            "id"
        };

        private static readonly string[] OldValueKeywords =
        {
            "previous value",
            "previousvalue",
            "prior value",
            "priorvalue",
            "old value",
            "oldvalue",  
            "before",    
            "old"                            
        };

        private static readonly string[] NewValueKeywords =
        {
            "updated value",
            "updatedvalue",    
            "current value",
            "currentvalue",    
            "new value",
            "newvalue",       
            "after",                             
            "new"                                
        };

        private static readonly string[] ReasonKeywords =
        {
            "reason for change",
            "reasonforchange",                      // common CDS terminology
            "Change Reason",                        // common eQMS/CSV terminology
            "reason",                                 // standard
            "justification",                          // QMS systems
            "comment",                                // common MES/general terminology
            "remarks",                                // common
            "rationale"                               // formal GxP systems
        };

        // Must be checked BEFORE ObjectKeywords — "object" is a substring of every entry here
        private static readonly string[] ObjectTypeKeywords =
        {
            "object type",
            "objecttype",
            "entity type",
            "entitytype",
            "record type",
            "recordtype",
            "item type",
            "itemtype",
            "module type",
            "moduletype",
            "data category",
            "datacategory",
            "category"
        };

        private static readonly string[] FieldKeywords =
        {
            "property",
            "field name",
            "fieldname",
            "field",
            "attribute"
        };

        private static readonly string[] SourceKeywords =
        {
            "source",
            "location",
            "machine id",
            "machineid",
            "workstation",
            "terminal id",
            "terminalid",
            "terminal",
            "station",
            "app"
        };

        private static readonly string[] ObjectKeywords =
        {
            "object name",
            "objectname",
            "object",           // generic — kept last inside the array so more-specific entries match first
            "entity",
            "module",
            "table",
            "parameter name",
            "parametername",
            "parameter",
            "target",
            "subject",
            "resource",
            "record name",
            "recordname",
            "item"
        };

        /// <summary>
        /// The audit trail attributes a file header can map to. The numeric order IS the order
        /// the attributes are tried in (first match wins), so keep it in step with the comments
        /// on each step below. Used both for the custom (<see cref="MappingKeywordSet"/>) and the
        /// built-in keyword lists.
        /// </summary>
        internal enum HeaderKind
        {
            // DateTime FIRST (more specific pattern)
            DateTime = 0,
            UserId,
            Operation,
            // ObjectType BEFORE Object -- "object" is a substring of "object type"
            ObjectType,
            // Field BEFORE Object -- "field name" is more specific than generic object keywords
            Field,
            Object,
            OldValue,
            NewValue,
            Reason,
            Source,
            // ID LAST (most generic pattern)
            UniqueIdentifier
        }

        private static readonly int KindCount = Enum.GetValues<HeaderKind>().Length;

        /// <summary>Built-in keywords per attribute, lowercased once, indexed by <see cref="HeaderKind"/>.</summary>
        private static readonly string[][] BuiltInLower = BuildBuiltInLower();

        private static string[][] BuildBuiltInLower()
        {
            var lists = new string[KindCount][];
            lists[(int)HeaderKind.DateTime] = Lower(DateTimeKeywords);
            lists[(int)HeaderKind.UserId] = Lower(UserIDKeywords);
            lists[(int)HeaderKind.Operation] = Lower(OperationKeywords);
            lists[(int)HeaderKind.ObjectType] = Lower(ObjectTypeKeywords);
            lists[(int)HeaderKind.Field] = Lower(FieldKeywords);
            lists[(int)HeaderKind.Object] = Lower(ObjectKeywords);
            lists[(int)HeaderKind.OldValue] = Lower(OldValueKeywords);
            lists[(int)HeaderKind.NewValue] = Lower(NewValueKeywords);
            lists[(int)HeaderKind.Reason] = Lower(ReasonKeywords);
            lists[(int)HeaderKind.Source] = Lower(SourceKeywords);
            lists[(int)HeaderKind.UniqueIdentifier] = Lower(UniqueIdentifierKeywords);
            return lists;
        }

        private static string[] Lower(string[] keywords) =>
            keywords.Select(k => k.ToLowerInvariant()).ToArray();

        /// <summary>
        /// The built-in header keywords per attribute, keyed by the matching
        /// <see cref="EngineSettings"/> property name (e.g. "UserIdKeywords"), so the Engine
        /// Settings page can show admins what is already recognised before they add their own.
        /// </summary>
        public static IReadOnlyDictionary<string, IReadOnlyList<string>> BuiltInKeywords { get; } =
            new Dictionary<string, IReadOnlyList<string>>
            {
                [nameof(EngineSettings.UserIdKeywords)] = UserIDKeywords,
                [nameof(EngineSettings.OperationKeywords)] = OperationKeywords,
                [nameof(EngineSettings.DateTimeKeywords)] = DateTimeKeywords,
                [nameof(EngineSettings.UniqueIdentifierKeywords)] = UniqueIdentifierKeywords,
                [nameof(EngineSettings.OldValueKeywords)] = OldValueKeywords,
                [nameof(EngineSettings.NewValueKeywords)] = NewValueKeywords,
                [nameof(EngineSettings.ReasonKeywords)] = ReasonKeywords,
                [nameof(EngineSettings.ObjectTypeKeywords)] = ObjectTypeKeywords,
                [nameof(EngineSettings.FieldKeywords)] = FieldKeywords,
                [nameof(EngineSettings.SourceKeywords)] = SourceKeywords,
                [nameof(EngineSettings.ObjectKeywords)] = ObjectKeywords
            };

        /// <summary>
        /// Maps a collection of CSV rows (represented as dictionaries) to AuditTrailInfo objects
        /// using header name heuristics.
        /// </summary>
        /// <param name="rows">The CSV rows to map</param>
        /// <param name="settings">Engine settings whose admin-added header keywords extend the
        /// built-in lists; null (or no keywords set) = built-in lists only.</param>
        /// <returns>A list of mapped AuditTrailInfo objects</returns>
        public static List<AuditTrailInfo> MapRowsToAuditTrailInfo(
            IEnumerable<Dictionary<string, object>> rows,
            EngineSettings? settings = null)
        {
            // Built once per scan, not per row -- see MappingKeywordSet.
            var keywords = MappingKeywordSet.FromSettings(settings);
            var mappedRows = new List<AuditTrailInfo>();

            foreach (var row in rows)
            {
                var info = MapRowToAuditTrailInfo(row, keywords);

                // Only add if at least one property populated
                if (info.UniqueIdentifier != null || info.Timestamp != null || info.UserID != null || info.Operation != null ||
                    info.ObjectType != null || info.Object != null || info.Field != null ||
                    info.OldValue != null || info.NewValue != null || info.Reason != null || info.Source != null)
                {
                    mappedRows.Add(info);
                }
            }

            return mappedRows;
        }

        /// <summary>
        /// Maps a single CSV row (represented as a dictionary) to an AuditTrailInfo object
        /// using header name heuristics.
        /// </summary>
        /// <param name="row">The CSV row to map</param>
        /// <param name="keywords">Admin-added header keywords (checked before the built-in
        /// lists); null = built-in lists only.</param>
        /// <returns>A mapped AuditTrailInfo object</returns>
        public static AuditTrailInfo MapRowToAuditTrailInfo(Dictionary<string, object> row, MappingKeywordSet? keywords = null)
        {
            keywords ??= MappingKeywordSet.Empty;

            var info = new AuditTrailInfo();

            foreach (var kv in row)
            {
                var key = (kv.Key ?? string.Empty).Trim();
                var val = kv.Value?.ToString();
                if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(val))
                    continue;

                switch (Classify(key.ToLowerInvariant(), keywords))
                {
                    case HeaderKind.DateTime:
                        info.TimestampRaw = val;
                        info.Timestamp = TryParseDateTime(val);
                        break;
                    case HeaderKind.UserId: info.UserID = val; break;
                    case HeaderKind.Operation: info.Operation = val; break;
                    case HeaderKind.ObjectType: info.ObjectType = val; break;
                    case HeaderKind.Field: info.Field = val; break;
                    case HeaderKind.Object: info.Object = val; break;
                    case HeaderKind.OldValue: info.OldValue = val; break;
                    case HeaderKind.NewValue: info.NewValue = val; break;
                    case HeaderKind.Reason: info.Reason = val; break;
                    case HeaderKind.Source: info.Source = val; break;
                    case HeaderKind.UniqueIdentifier: info.UniqueIdentifier = val; break;
                }
            }

            return info;
        }

        /// <summary>
        /// Decides which attribute a (lowercased) header belongs to: admin-added keywords first,
        /// so a custom keyword can't be shadowed by another attribute's built-in (e.g. a custom
        /// Old Value keyword "date before" would otherwise lose to the built-in DateTime "date");
        /// then the built-in keywords. Both passes use the same attribute order, first match wins.
        /// </summary>
        private static HeaderKind? Classify(string lowerHeader, MappingKeywordSet keywords)
        {
            for (var i = 0; i < KindCount; i++)
            {
                var custom = keywords.For((HeaderKind)i);
                if (custom.Length > 0 && ContainsAny(lowerHeader, custom))
                    return (HeaderKind)i;
            }

            for (var i = 0; i < KindCount; i++)
            {
                if (ContainsAny(lowerHeader, BuiltInLower[i]))
                    return (HeaderKind)i;
            }

            return null;
        }

        private static bool ContainsAny(string lowerHeader, string[] lowerKeywords)
        {
            foreach (var keyword in lowerKeywords)
            {
                if (lowerHeader.Contains(keyword))
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Attempts to parse a datetime string using multiple strategies and formats.
        /// </summary>
        /// <param name="value">The string value to parse</param>
        /// <returns>The parsed DateTime, or null if parsing fails</returns>
        public static DateTime? TryParseDateTime(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;

            var trimmedVal = value.Trim();

            // GxP Pre-processing: Many LIMS/QMS systems append " UTC" or " GMT".
            // C# handles "Z" natively but can struggle with literal " UTC" in non-exact parsing.
            if (trimmedVal.EndsWith(" UTC", StringComparison.OrdinalIgnoreCase))
                trimmedVal = trimmedVal.Substring(0, trimmedVal.Length - 4) + "Z";
            else if (trimmedVal.EndsWith(" GMT", StringComparison.OrdinalIgnoreCase))
                trimmedVal = trimmedVal.Substring(0, trimmedVal.Length - 4) + "Z";

            // 1. Built-in Roundtrip & Standard parsing (Best for standard ISO 8601)
            if (DateTime.TryParse(trimmedVal, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind, out var dt))
            {
                return dt;
            }

            if (DateTime.TryParse(trimmedVal, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces, out dt))
            {
                return dt;
            }

            if (DateTime.TryParse(trimmedVal, CultureInfo.CurrentCulture,
                    DateTimeStyles.AllowWhiteSpaces, out dt))
            {
                return dt;
            }

            // 2. Unix Timestamps (Common in GxP API payloads and system-to-system integrations)
            if (Regex.IsMatch(trimmedVal, @"^-?\d+$") && long.TryParse(trimmedVal, out long unixTime))
            {
                try
                {
                    if (trimmedVal.Length <= 10)
                        return DateTimeOffset.FromUnixTimeSeconds(unixTime).UtcDateTime;
                    if (trimmedVal.Length == 13)
                        return DateTimeOffset.FromUnixTimeMilliseconds(unixTime).UtcDateTime;
                    if (trimmedVal.Length >= 14 && trimmedVal.Length <= 18)
                        return new DateTime(unixTime, DateTimeKind.Utc);
                }
                catch (ArgumentOutOfRangeException) { /* Fall through */ }
            }

            // 3. GxP / Database / Legacy Formats
            string[] formats = {
            // High-Precision ISO 8601 (Microseconds & Ticks - Critical for Audit Trail ordering)
            "yyyy-MM-ddTHH:mm:ss.ffffff", "yyyy-MM-ddTHH:mm:ss.ffffffZ",
            "yyyy-MM-ddTHH:mm:ss.fffffff", "yyyy-MM-ddTHH:mm:ss.fffffffZ",

            // Legacy Oracle & SAP Formats (Very common in Pharma/Manufacturing)
            "dd-MMM-yy HH:mm:ss", "dd-MMM-yyyy HH:mm:ss",
            "dd-MMM-yy HH:mm:ss.fff", "dd-MMM-yyyy HH:mm:ss.fff",
            "dd-MMM-yy", "dd-MMM-yyyy",

            // RFC 1123 / Web Formats
            "ddd, dd MMM yyyy HH:mm:ss 'GMT'", "ddd, dd MMM yyyy HH:mm:ss 'UTC'",
            
            // Standard YMD
            "yyyy-MM-dd HH:mm:ss.fff", "yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm", "yyyy-MM-dd",
            "yyyy/MM/dd HH:mm:ss.fff", "yyyy/MM/dd HH:mm:ss", "yyyy/MM/dd",
            "yyyy.MM.dd HH:mm:ss.fff", "yyyy.MM.dd HH:mm:ss", "yyyy.MM.dd",
            "yyyyMMdd", 
            
            // Standard DMY
            "dd-MM-yyyy HH:mm:ss.fff", "dd-MM-yyyy HH:mm:ss", "dd-MM-yyyy",
            "dd/MM/yyyy HH:mm:ss.fff", "dd/MM/yyyy HH:mm:ss", "dd/MM/yyyy",
            "dd.MM.yyyy HH:mm:ss.fff", "dd.MM.yyyy HH:mm:ss", "dd.MM.yyyy",
            
            // Standard MDY
            "MM-dd-yyyy HH:mm:ss.fff", "MM-dd-yyyy HH:mm:ss", "MM-dd-yyyy",
            "MM/dd/yyyy HH:mm:ss.fff", "MM/dd/yyyy HH:mm:ss", "MM/dd/yyyy",
            "M/d/yyyy h:mm:ss tt", "M/d/yyyy h:mm tt", "M/d/yyyy",

            // Textual Months (e.g., 24 Oct 2023)
            "dd MMM yyyy HH:mm:ss", "dd MMM yyyy",
            "MMM dd, yyyy HH:mm:ss", "MMM dd, yyyy", 
            
            // Compact Log Signatures
            "yyyyMMddHHmmss", "yyyyMMddHHmmssfff", "yyyyMMdd_HHmmss", "yyyy-MM-dd_HH-mm-ss"
        };

            // Deliberately NOT DateTimeStyles.AssumeLocal here. None of the formats[] patterns
            // above carry any offset/timezone info, so "AssumeLocal" would only tag the result
            // as DateTimeKind.Local without ever actually knowing a real offset -- and a later
            // Kind == Local check (see ScanResultService's C2/C3 rules) would then convert it
            // using this *web server's* own OS time zone, which has nothing to do with either
            // the source system's time zone or EngineSettings.WorkdayTimeZone. That was a real,
            // user-reported bug: an ambiguous timestamp's rule-engine evaluation silently
            // depended on wherever this app happens to be hosted. Leaving these as Unspecified
            // instead makes them share the same, deliberate "assume it's local plant time in
            // WorkdayTimeZone" handling as every other ambiguous timestamp -- see
            // ScanResultService.ResolveTimestampToUtc.
            if (DateTime.TryParseExact(trimmedVal, formats, CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces, out dt))
            {
                return dt;
            }

            if (DateTime.TryParseExact(trimmedVal, formats, CultureInfo.CurrentCulture,
                    DateTimeStyles.AllowWhiteSpaces, out dt))
            {
                return dt;
            }

            return null;
        }
    }

    /// <summary>
    /// Admin-added header keywords (from <see cref="EngineSettings"/>), parsed and lowercased once
    /// per scan so <see cref="AuditTrailMapper"/>'s per-row loop does no splitting or case
    /// conversion. Matching is "header contains keyword", case-insensitive, like the built-in lists.
    /// </summary>
    public sealed class MappingKeywordSet
    {
        private static readonly char[] Separators = [',', '\n', '\r'];

        private readonly string[][] _lowerByKind;

        /// <summary>No custom keywords: the built-in lists alone decide.</summary>
        public static MappingKeywordSet Empty { get; } = new(null);

        private MappingKeywordSet(EngineSettings? settings)
        {
            _lowerByKind = new string[Enum.GetValues<AuditTrailMapper.HeaderKind>().Length][];

            void Set(AuditTrailMapper.HeaderKind kind, string? raw) =>
                _lowerByKind[(int)kind] = ParseList(raw).Select(k => k.ToLowerInvariant()).ToArray();

            Set(AuditTrailMapper.HeaderKind.DateTime, settings?.DateTimeKeywords);
            Set(AuditTrailMapper.HeaderKind.UserId, settings?.UserIdKeywords);
            Set(AuditTrailMapper.HeaderKind.Operation, settings?.OperationKeywords);
            Set(AuditTrailMapper.HeaderKind.ObjectType, settings?.ObjectTypeKeywords);
            Set(AuditTrailMapper.HeaderKind.Field, settings?.FieldKeywords);
            Set(AuditTrailMapper.HeaderKind.Object, settings?.ObjectKeywords);
            Set(AuditTrailMapper.HeaderKind.OldValue, settings?.OldValueKeywords);
            Set(AuditTrailMapper.HeaderKind.NewValue, settings?.NewValueKeywords);
            Set(AuditTrailMapper.HeaderKind.Reason, settings?.ReasonKeywords);
            Set(AuditTrailMapper.HeaderKind.Source, settings?.SourceKeywords);
            Set(AuditTrailMapper.HeaderKind.UniqueIdentifier, settings?.UniqueIdentifierKeywords);
        }

        /// <summary>Builds the keyword set for a scan from the engine settings (null = none).</summary>
        public static MappingKeywordSet FromSettings(EngineSettings? settings) =>
            settings == null ? Empty : new MappingKeywordSet(settings);

        internal string[] For(AuditTrailMapper.HeaderKind kind) => _lowerByKind[(int)kind];

        /// <summary>
        /// Splits a comma- or newline-separated keyword list: trims entries, drops blanks and
        /// case-insensitive duplicates, keeps the original casing and order. Also used by the
        /// Engine Settings page to validate and normalise what an admin typed.
        /// </summary>
        public static IReadOnlyList<string> ParseList(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return [];

            return raw
                .Split(Separators, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
    }
}