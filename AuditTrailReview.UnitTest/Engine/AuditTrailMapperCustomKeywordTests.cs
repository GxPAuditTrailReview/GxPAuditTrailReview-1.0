using AuditTrailReview.Engine;
using AuditTrailReview.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AuditTrailReview.UnitTest.Engine;

/// <summary>
/// Unit tests for the admin-added header keywords (Engine Settings, "Upload Header Mapping")
/// that extend <see cref="AuditTrailMapper"/>'s built-in lists via <see cref="MappingKeywordSet"/>.
/// </summary>
[TestClass]
public class AuditTrailMapperCustomKeywordTests
{
    private static Dictionary<string, object> D(params (string key, string value)[] entries)
        => entries.ToDictionary(e => e.key, e => (object)e.value);

    private static AuditTrailInfo Map(Dictionary<string, object> row, EngineSettings? settings)
        => AuditTrailMapper.MapRowToAuditTrailInfo(row, MappingKeywordSet.FromSettings(settings));

    [TestMethod]
    public void MapRowToAuditTrailInfo_CustomUserKeyword_MapsOtherwiseUnknownHeader()
    {
        var row = D(("Modifier", "jdoe"));

        var withKeyword = Map(row, new EngineSettings { UserIdKeywords = "Modifier" });
        var withoutKeyword = AuditTrailMapper.MapRowToAuditTrailInfo(row);

        Assert.AreEqual("jdoe", withKeyword.UserID);
        Assert.IsNull(withoutKeyword.UserID, "Without the custom keyword the header is unknown");
    }

    [TestMethod]
    public void MapRowToAuditTrailInfo_CustomKeyword_IsCaseInsensitive()
    {
        var info = Map(D(("MODIFIER NAME", "jdoe")), new EngineSettings { UserIdKeywords = "modifier" });

        Assert.AreEqual("jdoe", info.UserID);
    }

    [TestMethod]
    public void MapRowToAuditTrailInfo_CustomKeyword_BeatsEarlierCategoryBuiltIn()
    {
        // "date before" contains the built-in DateTime keyword "date", which is tried first.
        // A custom keyword must win, or it could never be used for this header.
        var info = Map(D(("Date Before", "old text")), new EngineSettings { OldValueKeywords = "date before" });

        Assert.AreEqual("old text", info.OldValue);
        Assert.IsNull(info.Timestamp);
        Assert.IsNull(info.TimestampRaw);
    }

    [TestMethod]
    public void MapRowToAuditTrailInfo_CustomKeywordsForSeveralAttributes_AllMapped()
    {
        var settings = new EngineSettings
        {
            DateTimeKeywords = "zeitpunkt",
            OperationKeywords = "vorgang",
            UniqueIdentifierKeywords = "ticket",
            ObjectKeywords = "gegenstand",
            ReasonKeywords = "begruendung",
            SourceKeywords = "rechner",
            ObjectTypeKeywords = "objektart",
            FieldKeywords = "feldname",
            OldValueKeywords = "alter wert",
            NewValueKeywords = "neuer wert"
        };
        var row = D(
            ("Zeitpunkt", "2024-01-15T10:00:00Z"),
            ("Vorgang", "Update"),
            ("Ticket Nummer", "T-7"),
            ("Gegenstand", "Pump 1"),
            ("Begruendung", "calibration"),
            ("Rechner", "PC-9"),
            ("Objektart", "Equipment"),
            ("Feldname", "Speed"),
            ("Alter Wert", "10"),
            ("Neuer Wert", "20"));

        var info = Map(row, settings);

        Assert.IsNotNull(info.Timestamp);
        Assert.AreEqual("Update", info.Operation);
        Assert.AreEqual("T-7", info.UniqueIdentifier);
        Assert.AreEqual("Pump 1", info.Object);
        Assert.AreEqual("calibration", info.Reason);
        Assert.AreEqual("PC-9", info.Source);
        Assert.AreEqual("Equipment", info.ObjectType);
        Assert.AreEqual("Speed", info.Field);
        Assert.AreEqual("10", info.OldValue);
        Assert.AreEqual("20", info.NewValue);
    }

    [TestMethod]
    public void MapRowToAuditTrailInfo_CustomKeywordsDoNotDisableBuiltIns()
    {
        var info = Map(D(("user", "jdoe"), ("Modifier", "ignored")), new EngineSettings { UserIdKeywords = "Modifier" });

        Assert.IsNotNull(info.UserID, "Built-in 'user' must still be recognised alongside the custom keyword");
    }

    [TestMethod]
    public void MapRowsToAuditTrailInfo_WithSettings_AppliesCustomKeywordsToEveryRow()
    {
        var rows = new List<Dictionary<string, object>>
        {
            D(("Modifier", "user1")),
            D(("Modifier", "user2"))
        };

        var results = AuditTrailMapper.MapRowsToAuditTrailInfo(rows, new EngineSettings { UserIdKeywords = "modifier" });

        Assert.AreEqual(2, results.Count);
        Assert.AreEqual("user1", results[0].UserID);
        Assert.AreEqual("user2", results[1].UserID);
    }

    [TestMethod]
    public void MapRowsToAuditTrailInfo_NullOrBlankKeywords_BehavesAsBuiltInsOnly()
    {
        var rows = new List<Dictionary<string, object>> { D(("Modifier", "jdoe")) };

        var nullSettings = AuditTrailMapper.MapRowsToAuditTrailInfo(rows, null);
        var blankSettings = AuditTrailMapper.MapRowsToAuditTrailInfo(rows, new EngineSettings { UserIdKeywords = " \r\n , ," });

        Assert.AreEqual(0, nullSettings.Count);
        Assert.AreEqual(0, blankSettings.Count);
    }

    [TestMethod]
    public void ParseList_MixedSeparatorsBlanksAndDuplicates_ReturnsCleanList()
    {
        var parsed = MappingKeywordSet.ParseList(" Modifier,\nmodifier ,, \r\nZeitgeber ");

        CollectionAssert.AreEqual(new[] { "Modifier", "Zeitgeber" }, parsed.ToArray());
    }

    [TestMethod]
    public void ParseList_NullOrWhitespace_ReturnsEmpty()
    {
        Assert.AreEqual(0, MappingKeywordSet.ParseList(null).Count);
        Assert.AreEqual(0, MappingKeywordSet.ParseList("  \r\n ").Count);
    }

    [TestMethod]
    public void BuiltInKeywords_CoversEveryEngineSettingsKeywordField()
    {
        var expected = new[]
        {
            nameof(EngineSettings.UserIdKeywords), nameof(EngineSettings.OperationKeywords),
            nameof(EngineSettings.DateTimeKeywords), nameof(EngineSettings.UniqueIdentifierKeywords),
            nameof(EngineSettings.OldValueKeywords), nameof(EngineSettings.NewValueKeywords),
            nameof(EngineSettings.ReasonKeywords), nameof(EngineSettings.ObjectTypeKeywords),
            nameof(EngineSettings.FieldKeywords), nameof(EngineSettings.SourceKeywords),
            nameof(EngineSettings.ObjectKeywords)
        };

        foreach (var name in expected)
        {
            Assert.IsTrue(AuditTrailMapper.BuiltInKeywords.TryGetValue(name, out var list), $"Missing {name}");
            Assert.IsTrue(list!.Count > 0, $"{name} has no built-in keywords");
        }
        Assert.AreEqual(expected.Length, AuditTrailMapper.BuiltInKeywords.Count);
        CollectionAssert.Contains(AuditTrailMapper.BuiltInKeywords[nameof(EngineSettings.UserIdKeywords)].ToList(), "user id");
    }
}
