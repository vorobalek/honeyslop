using System.Text.Json.Serialization;

namespace Honeyslop.Admin.Live.Contracts.Watches;

[JsonPolymorphic(TypeDiscriminatorPropertyName = "view")]
[JsonDerivedType(typeof(EntriesWatch), "entries")]
[JsonDerivedType(typeof(EntryWatch), "entry")]
[JsonDerivedType(typeof(HoneytokensWatch), "honeytokens")]
[JsonDerivedType(typeof(HoneytokenWatch), "honeytoken")]
[JsonDerivedType(typeof(RequestsWatch), "requests")]
[JsonDerivedType(typeof(RequestWatch), "request")]
[JsonDerivedType(typeof(ClientsWatch), "clients")]
[JsonDerivedType(typeof(ClientWatch), "client")]
[JsonDerivedType(typeof(ClientAbuseWatch), "clientAbuse")]
[JsonDerivedType(typeof(ReportsWatch), "reports")]
[JsonDerivedType(typeof(ReportWatch), "report")]
[JsonDerivedType(typeof(GeneratorsWatch), "generators")]
[JsonDerivedType(typeof(VersionsWatch), "versions")]
[JsonDerivedType(typeof(SettingsWatch), "settings")]
[JsonDerivedType(typeof(BlockedContactsWatch), "blockedContacts")]
public abstract record WatchRequest;
