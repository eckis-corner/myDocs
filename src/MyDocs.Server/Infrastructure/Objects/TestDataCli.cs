using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyCommon.Catalog;
using MyDocs.Server.Data;
using MyDocs.Server.Infrastructure.Audit;
using MyDocs.Server.Infrastructure.Search;
using MyDocs.Shared.Audit;
using MyDocs.Shared.Objects;

namespace MyDocs.Server.Infrastructure.Objects;

/// <summary>
/// Testdaten für die Entwicklung und Abnahmen, im laufenden Container:
/// <c>testdata create &lt;E-Mail&gt; --confirm</c> legt zu jedem Objekttyp, den myDocs führt, mindestens einen Eintrag
/// an, mit Verweisen untereinander, Ablageorten und einigen Zuständen im Lebenszyklus. Besitzer und zuständig ist die
/// Person des Kontos. <c>testdata remove &lt;E-Mail&gt; --confirm</c> legt alle Testdaten in den Papierkorb.
/// Erkennbar sind die Einträge an <see cref="Marker"/> in den Notizen; ein zweites Anlegen wird abgelehnt.
/// </summary>
internal static class TestDataCli
{
    public const string Marker = "[Testdaten]";

    private const string Usage = "Aufruf: testdata create <E-Mail-Adresse> --confirm | testdata remove <E-Mail-Adresse> --confirm";

    public static bool Handles(string[] args) => args is ["testdata", ..];

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(args);
        if (args is not ["testdata", "create" or "remove", var email, ..] || email.StartsWith("--", StringComparison.Ordinal))
        {
            await Console.Error.WriteLineAsync(Usage);
            return 2;
        }

        var create = args[1] == "create";
        if (!args.Contains("--confirm", StringComparer.Ordinal))
        {
            await Console.Error.WriteLineAsync(create
                ? $"Legt Testdaten zu allen Objekttypen für {email} an. Zum Ausführen --confirm anhängen."
                : $"Legt alle Testdaten von {email} in den Papierkorb. Zum Ausführen --confirm anhängen.");
            return 2;
        }

        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var db = scope.ServiceProvider.GetRequiredService<MyDocsDbContext>();
        if (await users.FindByEmailAsync(email.Trim()) is not { } user
            || await db.Persons.FirstOrDefaultAsync(p => p.UserId == user.Id && !p.IsDeleted) is not { } person)
        {
            await Console.Error.WriteLineAsync($"Kein Konto mit Person im Haushalt für die Adresse {email}.");
            return 1;
        }

        if (create)
        {
            if (await db.Objects.AnyAsync(o => !o.IsDeleted && o.Notes != null && o.Notes.Contains(Marker)))
            {
                await Console.Error.WriteLineAsync("Es gibt schon Testdaten. Erst mit „testdata remove …“ in den Papierkorb legen.");
                return 1;
            }

            var count = await CreateAsync(scope.ServiceProvider, user, person);
            await Console.Out.WriteLineAsync($"{count} Einträge für {person.DisplayName} angelegt.");
        }
        else
        {
            var count = await RemoveAsync(scope.ServiceProvider, user);
            await Console.Out.WriteLineAsync($"{count} Einträge in den Papierkorb gelegt.");
        }

        return 0;
    }

    /// <summary>Legt alle Testdaten an und liefert die Zahl der Einträge.</summary>
    internal static async Task<int> CreateAsync(IServiceProvider services, AppUser user, Person person)
    {
        var db = services.GetRequiredService<MyDocsDbContext>();
        var audit = services.GetRequiredService<AuditLog>();
        var time = services.GetRequiredService<TimeProvider>();
        var seed = new Seed(user.Id, person, time.GetUtcNow());
        seed.Build();
        // Firmen aus Versicherer, Bank, Anbieter … wie beim Update (284), als Testdaten gekennzeichnet.
        var companies = await db.Objects.Where(o => !o.IsDeleted && o.TypeKey == ObjectCatalog.CompanyType).ToListAsync();
        seed.Items.AddRange(CompanyUpgrade.Link(seed.Items, companies, person.Id, time.GetUtcNow(), Marker));
        foreach (var item in seed.Items)
        {
            SearchIndex.Update(item);
            db.Objects.Add(item);
            audit.Add(AuditActions.ObjectCreated, user.Id, item.OwnerPersonId, item.Id, title: item.Title, details: "Testdaten");
        }

        await db.SaveChangesAsync();
        return seed.Items.Count;
    }

    /// <summary>Legt alle Testdaten in den Papierkorb (wie „Löschen“ in der App) und liefert die Zahl der Einträge.</summary>
    internal static async Task<int> RemoveAsync(IServiceProvider services, AppUser user)
    {
        var db = services.GetRequiredService<MyDocsDbContext>();
        var audit = services.GetRequiredService<AuditLog>();
        var now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var items = await db.Objects.Where(o => !o.IsDeleted && o.Notes != null && o.Notes.Contains(Marker)).ToListAsync();
        foreach (var item in items)
        {
            item.IsDeleted = true;
            item.DeletedAt = now;
            db.ObjectHistory.Add(new ObjectHistoryEntry { ObjectId = item.Id, At = now, ActorId = user.Id, Field = "deleted", NewValue = "true" });
            audit.Add(AuditActions.ObjectDeleted, user.Id, item.OwnerPersonId, item.Id, title: item.Title, details: "Testdaten");
        }

        await db.SaveChangesAsync();
        return items.Count;
    }

    /// <summary>Die Einträge selbst; Datumsangaben relativ zu heute, damit Wiedervorlagen und Fristen passen.</summary>
    private sealed class Seed(Guid userId, Person person, DateTimeOffset now)
    {
        private readonly DateOnly _today = DateOnly.FromDateTime(now.UtcDateTime);

        public List<DocObject> Items { get; } = [];

        private string Name => person.DisplayName;

        private string Address => person.Address ?? "Musterstraße 12\n80331 München";

        public void Build()
        {
            // Ablageorte (14) zuerst: andere Einträge übernehmen ihren Namen.
            var cabinet = Add("location", "Arbeitszimmer, Ordnerschrank", new()
            {
                ["locationDescription"] = "Grauer Schrank links, Ordner nach Bereichen beschriftet",
                ["address"] = Address,
            });
            var safe = Add("location", "Tresor im Keller", new()
            {
                ["locationDescription"] = "Kleiner Wandtresor hinter dem Regal",
                ["locationAccess"] = "Zahlenkombination im Passwortmanager, Eintrag „Tresor“",
            });

            // Kontakte (10)
            var taxAdvisor = Add("contact", "Steuerkanzlei Berger", new()
            {
                ["contactRole"] = "taxAdvisor", ["name"] = "Dr. Anna Berger", ["company"] = "Steuerkanzlei Berger & Partner",
                ["phone"] = "+49 89 1234567", ["email"] = "kanzlei@example.org", ["address"] = "Sendlinger Str. 5\n80331 München",
                ["notifyOnDeath"] = "true",
            });
            var gp = Add("contact", "Hausarztpraxis Dr. Huber", new()
            {
                ["contactRole"] = "gp", ["name"] = "Dr. Markus Huber", ["company"] = "Gemeinschaftspraxis am Markt",
                ["phone"] = "+49 89 7654321", ["email"] = "praxis-huber@example.org",
            });
            var broker = Add("contact", "Versicherungsmakler Schulz", new()
            {
                ["contactRole"] = "insuranceBroker", ["name"] = "Thomas Schulz", ["company"] = "Schulz Finanz GmbH",
                ["phone"] = "+49 89 5550100", ["email"] = "t.schulz@example.org",
            });
            var landlord = Add("contact", "Vermieterin Frau Lehmann", new()
            {
                ["contactRole"] = "landlord", ["name"] = "Gisela Lehmann", ["phone"] = "+49 89 4433221",
                ["address"] = "Lindenweg 3\n82008 Unterhaching",
            });
            var employer = Add("contact", "Arbeitgeber Muster AG", new()
            {
                ["contactRole"] = "employer", ["name"] = "Personalabteilung", ["company"] = "Muster AG",
                ["phone"] = "+49 89 9000-0", ["email"] = "personal@example.org", ["notifyOnDeath"] = "true",
            });
            var garage = Add("contact", "Autohaus Meier", new()
            {
                ["contactRole"] = "other", ["name"] = "Werkstatt Meier", ["company"] = "Autohaus Meier GmbH", ["phone"] = "+49 89 3030300",
            });
            var school = Add("contact", "Technische Universität München", new()
            {
                ["contactRole"] = "other", ["name"] = "Studierendensekretariat", ["company"] = "Technische Universität München",
                ["email"] = "studium@example.org",
            });
            var energy = Add("contact", "Stadtwerke Kundenservice", new()
            {
                ["contactRole"] = "other", ["name"] = "Kundenservice", ["company"] = "Stadtwerke München", ["phone"] = "+49 800 7967960",
            });

            // Über mich (0)
            Add("personal", $"Persönliche Daten {Name}", new()
            {
                ["fullName"] = Name, ["birthDate"] = "1984-05-17", ["birthPlace"] = "Augsburg", ["address"] = Address,
                ["maritalStatus"] = "married", ["nationality"] = "deutsch", ["taxId"] = "12 345 678 901",
                ["pensionInsuranceNumber"] = "12 170584 M 012", ["healthInsuranceNumber"] = "A123456789",
            }, privately: true);
            Add("idDocument", "Personalausweis", new()
            {
                ["idDocumentKind"] = "idCard", ["number"] = "L01X00T47", ["authority"] = "Stadt München, Bürgerbüro",
            }, expires: _today.AddDays(70), privately: true);
            var oldPassport = Add("idDocument", "Reisepass (alt)", new()
            {
                ["idDocumentKind"] = "passport", ["number"] = "C01X00T41", ["authority"] = "Stadt München, Bürgerbüro",
            }, expires: _today.AddMonths(-3), privately: true);
            var passport = Add("idDocument", "Reisepass", new()
            {
                ["idDocumentKind"] = "passport", ["number"] = "C01X0R4K8", ["authority"] = "Stadt München, Bürgerbüro",
            }, expires: _today.AddYears(9), privately: true);
            State(oldPassport, LifecycleStates.Replaced, replacedBy: passport);
            Add("idDocument", "Führerschein", new()
            {
                ["idDocumentKind"] = "driversLicense", ["number"] = "B072RRE2I55", ["authority"] = "Landratsamt Augsburg",
            }, expires: _today.AddYears(6), privately: true);
            Add("education", "Studium Informatik", new()
            {
                ["educationKind"] = "university", ["student"] = Name, ["institution"] = Ref(school), ["startDate"] = "2003-10-01",
                ["endDate"] = "2009-03-31", ["qualification"] = "Diplom-Informatiker",
            }, privately: true);
            Add("education", "Gymnasium", new()
            {
                ["educationKind"] = "school", ["student"] = Name, ["startDate"] = "1994-09-13", ["endDate"] = "2003-06-27",
                ["qualification"] = "Abitur",
            }, privately: true);

            // Bankkonten & Depots (1)
            var checking = Add("bankAccount", "Girokonto Stadtsparkasse", new()
            {
                ["bank"] = "Stadtsparkasse München", ["iban"] = "DE89370400440532013000", ["bic"] = "SSKMDEMMXXX",
                ["accountKind"] = "joint", ["holder"] = Name, ["coHolder"] = "Partnerin", ["powerOfAttorney"] = "Partnerin",
                ["poaBeyondDeath"] = "true", ["onlineBanking"] = "true",
            });
            var savings = Add("bankAccount", "Tagesgeld ING", new()
            {
                ["bank"] = "ING", ["iban"] = "DE02500105170137075030", ["bic"] = "INGDDEFFXXX", ["accountKind"] = "overnight",
                ["holder"] = Name, ["onlineBanking"] = "true",
            }, privately: true);
            var oldAccount = Add("bankAccount", "Girokonto Postbank (aufgelöst)", new()
            {
                ["bank"] = "Postbank", ["iban"] = "DE02100100100006820101", ["bic"] = "PBNKDEFFXXX", ["accountKind"] = "checking", ["holder"] = Name,
            });
            State(oldAccount, LifecycleStates.Ended, _today.AddYears(-1));
            Add("depot", "Depot Comdirect", new()
            {
                ["broker"] = "comdirect", ["depotNumber"] = "123456789", ["settlementAccount"] = Ref(savings), ["holder"] = Name,
                ["approxValue"] = "48250.00", ["valueDate"] = Date(-14),
            }, privately: true);
            Add("safeDeposit", "Schließfach Stadtsparkasse", new()
            {
                ["bank"] = "Stadtsparkasse München", ["branch"] = "Filiale Marienplatz", ["boxNumber"] = "0815",
                ["keyLocation"] = safe.Title, ["authorizedPersons"] = "Partnerin",
                ["contents"] = "Goldmünzen, Originale der Grundbuchauszüge, Familienschmuck",
            }, locations: new() { ["keyLocation"] = safe.Id });

            // Kreditkarten (2)
            var visa = Add("card", "Visa Kreditkarte", new()
            {
                ["cardKind"] = "visa", ["issuer"] = "Stadtsparkasse München", ["cardholder"] = Name, ["last4"] = "4242",
                ["referenceAccount"] = Ref(checking), ["blockHotline"] = "116 116", ["annualFee"] = "39.00",
                ["includedInsurances"] = "Auslandsreisekrankenversicherung, Mietwagen-Vollkasko",
            }, expires: _today.AddMonths(-1));
            Add("card", "Girocard", new()
            {
                ["cardKind"] = "girocard", ["issuer"] = "Stadtsparkasse München", ["cardholder"] = Name, ["last4"] = "1234",
                ["referenceAccount"] = Ref(checking), ["blockHotline"] = "116 116",
            }, expires: _today.AddYears(3));

            // Immobilie und Fahrzeug vor den Krediten und Versicherungen, die darauf verweisen.
            var house = Add("property", "Eigentumswohnung Lindenweg", new()
            {
                ["propertyKind"] = "apartment", ["address"] = "Lindenweg 3\n82008 Unterhaching", ["owners"] = $"{Name}, Partnerin je zur Hälfte",
                ["landRegistry"] = "Amtsgericht München, Grundbuch von Unterhaching, Blatt 4711", ["acquisitionYear"] = "2016",
                ["approxValue"] = "520000.00", ["rented"] = "true", ["tenant"] = "Familie Yilmaz", ["rentIncome"] = "1250.00",
                ["keyLocation"] = cabinet.Title,
            }, locations: new() { ["keyLocation"] = cabinet.Id });
            var car = Add("vehicle", "VW Golf", new()
            {
                ["vehicleKind"] = "car", ["makeModel"] = "VW Golf 8 Variant", ["licensePlate"] = "M-AB 1234", ["vin"] = "WVWZZZCDZMW012345",
                ["keeper"] = Name, ["owner"] = Name, ["titleLocation"] = cabinet.Title, ["spareKey"] = "Schlüsselbrett im Flur",
                ["garage"] = Ref(garage),
            }, locations: new() { ["titleLocation"] = cabinet.Id });
            var oldCar = Add("vehicle", "Opel Corsa (verkauft)", new()
            {
                ["vehicleKind"] = "car", ["makeModel"] = "Opel Corsa D", ["licensePlate"] = "M-XY 987", ["keeper"] = Name,
            });
            State(oldCar, LifecycleStates.Disposed, _today.AddMonths(-8));

            // Kredite (3)
            var mortgage = Add("loan", "Baufinanzierung Wohnung", new()
            {
                ["loanDirection"] = "iOwe", ["loanKind"] = "mortgage", ["counterparty"] = "Stadtsparkasse München", ["contractNumber"] = "BF-2016-4471",
                ["borrower"] = $"{Name}, Partnerin", ["originalAmount"] = "380000.00", ["outstandingAmount"] = "214500.00",
                ["outstandingDate"] = Date(-30), ["installment"] = "1480.00", ["frequency"] = "monthly", ["interestRate"] = "1.45",
                ["termUntil"] = Date(400), ["creditLifeInsurance"] = "false", ["collateral"] = Ref(house), ["debitAccount"] = Ref(checking),
            }, expires: _today.AddDays(400));
            Add("loan", "Privatdarlehen an Bruder", new()
            {
                ["loanDirection"] = "owedToMe", ["loanKind"] = "private", ["counterparty"] = "Bruder", ["originalAmount"] = "5000.00",
                ["outstandingAmount"] = "2000.00", ["outstandingDate"] = Date(-10),
            }, privately: true);
            house.Fields["financing"] = Ref(mortgage);

            // Versicherungen (4)
            var health = Add("insurance", "Krankenversicherung TK", new()
            {
                ["insuranceKind"] = "health", ["insurer"] = "Techniker Krankenkasse", ["policyNumber"] = "A123456789", ["policyholder"] = Name,
                ["insuredPerson"] = Name, ["healthSystem"] = "statutory", ["insuredNumber"] = "A123456789", ["startDate"] = "2009-04-01",
            }, privately: true);
            Add("insurance", "Privathaftpflicht", new()
            {
                ["insuranceKind"] = "liability", ["insurer"] = "HUK-Coburg", ["policyNumber"] = "PHV-998877", ["policyholder"] = Name,
                ["sumInsured"] = "50000000.00", ["premium"] = "68.40", ["frequency"] = "yearly", ["startDate"] = "2012-01-01",
                ["mainDueDate"] = "01.01.", ["noticePeriod"] = "months3", ["paymentAccount"] = Ref(checking),
                ["broker"] = Ref(broker),
            });
            var building = Add("insurance", "Wohngebäudeversicherung", new()
            {
                ["insuranceKind"] = "building", ["insurer"] = "Allianz", ["policyNumber"] = "WG-55443322", ["policyholder"] = Name,
                ["premium"] = "412.00", ["frequency"] = "yearly", ["mainDueDate"] = "01.07.", ["noticePeriod"] = "months3",
                ["paymentAccount"] = Ref(checking), ["property"] = Ref(house),
            });
            house.Fields["buildingInsurance"] = Ref(building);
            var carInsurance = Add("insurance", "Kfz-Versicherung Golf", new()
            {
                ["insuranceKind"] = "car", ["insurer"] = "HUK24", ["policyNumber"] = "KH-1234-5678", ["policyholder"] = Name,
                ["premium"] = "54.20", ["frequency"] = "monthly", ["mainDueDate"] = "01.01.", ["noticePeriod"] = "months1",
                ["paymentAccount"] = Ref(checking), ["vehicle"] = Ref(car), ["licensePlate"] = "M-AB 1234", ["noClaimsClass"] = "SF 12",
            });
            car.Fields["vehicleInsurance"] = Ref(carInsurance);
            Add("insurance", "Risikolebensversicherung", new()
            {
                ["insuranceKind"] = "termLife", ["insurer"] = "Hannoversche", ["policyNumber"] = "RL-776655", ["policyholder"] = Name,
                ["insuredPerson"] = Name, ["beneficiaries"] = "Partnerin", ["sumInsured"] = "250000.00", ["premium"] = "24.90",
                ["frequency"] = "monthly", ["startDate"] = "2016-08-01", ["paymentAccount"] = Ref(checking), ["broker"] = Ref(broker),
                ["deathNotificationPeriod"] = "unverzüglich, spätestens 3 Tage",
            }, expires: new DateOnly(2046, 7, 31), privately: true);

            // Verträge & Abos (5)
            Add("contract", "Strom Stadtwerke", new()
            {
                ["contractKind"] = "electricity", ["provider"] = "Stadtwerke München", ["customerNumber"] = "SWM-4455667",
                ["contractNumber"] = "STR-2023-0815", ["holder"] = Name, ["cost"] = "96.00", ["frequency"] = "monthly",
                ["paymentAccount"] = Ref(checking), ["noticePeriod"] = "months1", ["specialTerminationOnDeath"] = "true",
            }, notes: $"Ansprechpartner siehe Kontakt „{energy.Title}“.");
            Add("contract", "Mietvertrag Wohnung Lindenweg", new()
            {
                ["contractKind"] = "rent", ["provider"] = "Gisela Lehmann", ["holder"] = $"{Name}, Partnerin", ["cost"] = "1350.00",
                ["frequency"] = "monthly", ["paymentAccount"] = Ref(checking), ["noticePeriod"] = "months3", ["landlord"] = Ref(landlord),
                ["deposit"] = "4050.00", ["depositAccount"] = Ref(savings),
            });
            var internet = Add("contract", "Internet und Festnetz", new()
            {
                ["contractKind"] = "internet", ["provider"] = "Telekom", ["customerNumber"] = "TK-55443322", ["cost"] = "44.95",
                ["frequency"] = "monthly", ["paymentAccount"] = Ref(checking), ["noticePeriod"] = "months1",
            }, expires: _today.AddDays(45));
            Add("contract", "Streaming-Abo", new()
            {
                ["contractKind"] = "streaming", ["provider"] = "Netflix", ["startDate"] = _today.AddMonths(-20).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), ["renewal"] = "months1", ["cost"] = "13.99", ["frequency"] = "monthly",
                ["paymentAccount"] = Ref(checking), ["noticePeriod"] = "months1",
            }, privately: true);
            var gym = Add("contract", "Fitnessstudio", new()
            {
                ["contractKind"] = "gym", ["provider"] = "FitX", ["customerNumber"] = "FX-102938", ["cost"] = "24.99", ["frequency"] = "monthly",
                ["paymentAccount"] = Ref(checking), ["noticePeriod"] = "weeks4",
            }, privately: true);
            State(gym, LifecycleStates.Cancelled, _today.AddMonths(2));
            var mobile = Add("contract", "Mobilfunk (alter Vertrag)", new()
            {
                ["contractKind"] = "mobile", ["provider"] = "Vodafone", ["cost"] = "29.99", ["frequency"] = "monthly",
                ["paymentAccount"] = Ref(oldAccount),
            }, privately: true);
            State(mobile, LifecycleStates.Ended, _today.AddMonths(-6));

            // Urkunden & Dokumente (6): das Original braucht einen Ablageort.
            Add("legalDocument", "Geburtsurkunde", new()
            {
                ["documentKind"] = "birth", ["issuer"] = "Standesamt Augsburg", ["number"] = "G 1234/1984", ["issueDate"] = "1984-05-22",
                ["register"] = "none",
            }, privately: true, notes: $"Original: {cabinet.Title}");
            Add("legalDocument", "Vorsorgevollmacht", new()
            {
                ["documentKind"] = "healthcareProxy", ["issueDate"] = "2021-03-15", ["copiesWith"] = "Partnerin, Hausarzt",
                ["authorizedPersons"] = "Partnerin, Bruder", ["register"] = "provisionRegister", ["registrationNumber"] = "ZVR-2021-123456",
            }, privately: true, notes: $"Original: {safe.Title}");
            Add("legalDocument", "Testament", new()
            {
                ["documentKind"] = "will", ["issuer"] = "Notariat Dr. Klein", ["issueDate"] = "2022-11-02", ["register"] = "testamentRegister",
                ["registrationNumber"] = "ZTR-2022-987654",
            }, privately: true, notes: $"Original: {safe.Title}");
            var taxes = Add("taxes", "Steuern", new()
            {
                ["taxOffice"] = "Finanzamt München", ["taxNumber"] = "143/123/45678", ["taxAdvisor"] = Ref(taxAdvisor),
                ["recordsLocation"] = cabinet.Title,
            }, locations: new() { ["recordsLocation"] = cabinet.Id });
            Add("correspondence", "Einspruch Steuerbescheid", new()
            {
                ["counterpart"] = Ref(taxAdvisor), ["caseNumber"] = "143/123/45678 – ESt " + (_today.Year - 2), ["startedOn"] = Date(-60),
                ["relatedEntry"] = Ref(taxes),
            });
            var landlordLetters = Add("correspondence", "Nebenkostenabrechnung Vermieterin", new()
            {
                ["counterpart"] = Ref(landlord), ["startedOn"] = Date(-120),
            });
            State(landlordLetters, LifecycleStates.Done, _today.AddDays(-90));

            // Vermögen (7)
            Add("asset", "Goldmünzen", new()
            {
                ["assetKind"] = "preciousMetal", ["description"] = "10 × Krügerrand 1 oz", ["approxValue"] = "23000.00", ["valueDate"] = Date(-7),
                ["storageLocation"] = safe.Title, ["proof"] = "Kaufbelege im Ordner „Vermögen“",
            }, privately: true, locations: new() { ["storageLocation"] = safe.Id });

            // Digitaler Nachlass (8)
            Add("onlineAccount", "E-Mail-Postfach", new()
            {
                ["onlineAccountKind"] = "email", ["service"] = "Posteo", ["username"] = "vorname.nachname@example.org",
                ["passwordManagerEntry"] = "Posteo", ["twoFactorDevice"] = "Smartphone", ["legacyContactSet"] = "false",
            }, privately: true);
            var google = Add("onlineAccount", "Google-Konto", new()
            {
                ["onlineAccountKind"] = "cloud", ["service"] = "Google", ["username"] = "vorname.nachname@example.com",
                ["passwordManagerEntry"] = "Google", ["legacyContactSet"] = "true",
            }, privately: true);
            Add("domain", "Familien-Domain", new()
            {
                ["domainName"] = "familie-muster.de", ["registrar"] = "INWX", ["customerNumber"] = "INWX-334455", ["contractNumber"] = "A-2021-0815",
            }, expires: _today.AddMonths(5));
            Add("cryptoWallet", "Hardware-Wallet", new()
            {
                ["walletKind"] = "hardware", ["provider"] = "Ledger Nano S", ["seedLocation"] = safe.Title, ["approxValue"] = "1800.00",
            }, privately: true, locations: new() { ["seedLocation"] = safe.Id });
            Add("device", "Smartphone", new()
            {
                ["deviceKind"] = "smartphone", ["deviceName"] = "iPhone 15", ["unlockEntry"] = "Passwortmanager, Eintrag „iPhone“",
            }, privately: true);
            var nasDevice = Add("device", "NAS", new()
            {
                ["deviceKind"] = "nas", ["deviceName"] = "Synology DS920+", ["unlockEntry"] = "Passwortmanager, Eintrag „NAS Admin“",
            });

            // Passwortmanager (9)
            Add("passwordManager", "Bitwarden", new()
            {
                ["product"] = "Bitwarden", ["account"] = "vorname.nachname@example.org", ["pmEmergency"] = "emergencyContact",
                ["emergencyContacts"] = "Partnerin", ["providerWaitingPeriod"] = "7 Tage", ["masterPasswordLocation"] = safe.Title,
                ["instructions"] = "Notfallzugriff in Bitwarden anfordern, nach 7 Tagen wird er freigegeben.",
            }, privately: true, locations: new() { ["masterPasswordLocation"] = safe.Id });

            // Einkommen, Rente & Steuern (13)
            Add("employment", "Anstellung Muster AG", new()
            {
                ["employer"] = Ref(employer), ["personnelNumber"] = "P-004711", ["employmentKind"] = "employed", ["salaryAccount"] = Ref(checking),
            }, privately: true);
            Add("pension", "Gesetzliche Rente", new()
            {
                ["pensionKind"] = "statutory", ["provider"] = "Deutsche Rentenversicherung Bund", ["contractNumber"] = "12 170584 M 012",
                ["survivorBenefit"] = "true",
            }, privately: true);
            Add("pension", "Betriebsrente", new()
            {
                ["pensionKind"] = "company", ["provider"] = "Muster AG Pensionskasse", ["contractNumber"] = "BAV-88112",
                ["survivorBenefit"] = "true",
            }, privately: true);
            var lastYear = _today.Year - 1;
            Add("taxYear", $"Steuererklärung {lastYear}", new()
            {
                ["year"] = lastYear.ToString(System.Globalization.CultureInfo.InvariantCulture), ["taxRecord"] = Ref(taxes),
                ["taxAdvisor"] = Ref(taxAdvisor), ["filingDeadline"] = FieldValues.FromDate(new DateOnly(lastYear + 2, 2, 28)),
            });
            var previous = Add("taxYear", $"Steuererklärung {lastYear - 1}", new()
            {
                ["year"] = (lastYear - 1).ToString(System.Globalization.CultureInfo.InvariantCulture), ["taxRecord"] = Ref(taxes),
                ["taxAdvisor"] = Ref(taxAdvisor), ["filingDeadline"] = FieldValues.FromDate(new DateOnly(lastYear + 1, 4, 30)),
                ["filedOn"] = Date(-150), ["assessmentDate"] = Date(-20), ["objectionDeadline"] = Date(11), ["taxResult"] = "1243.50",
            });
            State(previous, LifecycleStates.Assessed);

            // Anschaffungen & Rechnungen (15)
            Add("purchase", "Waschmaschine", new()
            {
                ["purchaseKind"] = "appliance", ["makeModel"] = "Miele WWD 320", ["serialNumber"] = "000123456789", ["retailer"] = "MediaMarkt",
                ["purchaseDate"] = Date(-700), ["purchasePrice"] = "899.00", ["statutoryWarrantyUntil"] = Date(30),
                ["paymentAccount"] = Ref(checking),
            }, expires: _today.AddDays(30 + 365));
            Add("purchase", "Laptop", new()
            {
                ["purchaseKind"] = "electronics", ["makeModel"] = "MacBook Air 13\" M3", ["serialNumber"] = "C02XY1234ABC", ["retailer"] = "Apple Store",
                ["purchaseDate"] = Date(-200), ["purchasePrice"] = "1299.00", ["statutoryWarrantyUntil"] = Date(530),
                ["paymentAccount"] = Ref(visa),
            }, expires: _today.AddDays(165), privately: true);
            Add("invoice", "Heizungswartung", new()
            {
                ["invoiceKind"] = "craftsman", ["issuer"] = "Heizungsbau Wagner", ["invoiceDate"] = Date(-40), ["amount"] = "238.00",
                ["laborCost"] = "180.00", ["paidOn"] = Date(-30), ["paymentAccount"] = Ref(checking), ["taxRelevant"] = "true",
                ["taxYear"] = _today.AddDays(-40).Year.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });
            Add("invoice", "Fensterreinigung", new()
            {
                ["invoiceKind"] = "householdService", ["issuer"] = "Glanz & Klar Reinigung", ["invoiceDate"] = Date(-15), ["amount"] = "119.00",
                ["laborCost"] = "119.00", ["taxRelevant"] = "true",
                ["taxYear"] = _today.AddDays(-15).Year.ToString(System.Globalization.CultureInfo.InvariantCulture),
            });

            // Gesundheit (16)
            var doctor = Add("healthProvider", $"Hausarzt {Name}", new()
            {
                ["patient"] = Name, ["medicalSpecialty"] = "gp", ["doctor"] = Ref(gp), ["healthInsurance"] = Ref(health),
                ["treatment"] = "Jährlicher Check-up, Impfungen",
            }, privately: true);
            Add("healthProvider", "Zahnarzt", new()
            {
                ["patient"] = Name, ["medicalSpecialty"] = "dentist", ["healthInsurance"] = Ref(health), ["treatment"] = "Prophylaxe halbjährlich",
            }, privately: true);
            Add("medicalBill", "Rechnung Brille", new()
            {
                ["patient"] = Name, ["doctor"] = Ref(doctor), ["invoiceDate"] = Date(-25), ["amount"] = "640.00", ["paidOn"] = Date(-20),
                ["paymentAccount"] = Ref(checking), ["submittedTo"] = Ref(health), ["submittedOn"] = Date(-18), ["reimbursedAmount"] = "120.00",
                ["reimbursedOn"] = Date(-5), ["taxRelevant"] = "true",
                ["taxYear"] = _today.AddDays(-25).Year.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }, privately: true);

            // Technik & Netzwerk (17)
            var homeNetwork = Add("network", "Heimnetz", new()
            {
                ["networkKind"] = "home", ["internetContract"] = Ref(internet), ["wifiName"] = "Muster-WLAN", ["passwordManagerEntry"] = "WLAN Heimnetz",
                ["subnet"] = "192.168.178.0/24", ["gateway"] = "192.168.178.1", ["dhcpRange"] = "192.168.178.20 – 192.168.178.200",
                ["dnsServer"] = "192.168.178.1", ["remoteAccess"] = "WireGuard-VPN über den Router\nPortfreigabe 443 → NAS (Reverse Proxy für myDocs)",
            });
            var iotNetwork = Add("network", "IoT-Netz", new()
            {
                ["networkKind"] = "iot", ["wifiName"] = "Muster-IoT", ["passwordManagerEntry"] = "WLAN IoT", ["subnet"] = "192.168.30.0/24",
                ["gateway"] = "192.168.30.1", ["vlanId"] = "30",
            });
            var router = Add("techDevice", "Router", new()
            {
                ["techDeviceKind"] = "router", ["makeModel"] = "AVM FRITZ!Box 7590 AX", ["serialNumber"] = "A123.456.78.901.234", ["installedAt"] = "Flur, Medienverteiler",
                ["connectionKind"] = "lan", ["network"] = Ref(homeNetwork), ["hostname"] = "fritz.box", ["ipAddress"] = "192.168.178.1",
                ["operatingSystem"] = "FRITZ!OS 8.0", ["passwordManagerEntry"] = "FRITZ!Box Admin", ["retailer"] = "Cyberport",
                ["purchaseDate"] = Date(-400), ["purchasePrice"] = "279.00", ["statutoryWarrantyUntil"] = Date(330), ["paymentAccount"] = Ref(checking),
            }, expires: _today.AddDays(330));
            homeNetwork.Fields["router"] = Ref(router);
            iotNetwork.Fields["router"] = Ref(router);
            var nas = Add("techDevice", "NAS", new()
            {
                ["techDeviceKind"] = "server", ["makeModel"] = "Synology DS920+", ["serialNumber"] = "2080ABC123456", ["installedAt"] = "Arbeitszimmer, Regal",
                ["connectionKind"] = "lan", ["network"] = Ref(homeNetwork), ["hostname"] = "nas", ["ipAddress"] = "192.168.178.10",
                ["macAddress"] = "00:11:32:AB:CD:EF", ["operatingSystem"] = "DSM 7.2",
                ["installedSoftware"] = "Synology Photos\nHyper Backup → externe Platte, täglich 2 Uhr",
                ["passwordManagerEntry"] = "NAS Admin", ["emergencyDevice"] = Ref(nasDevice), ["retailer"] = "Alternate",
                ["purchaseDate"] = Date(-900), ["purchasePrice"] = "549.00",
            }, expires: _today.AddDays(195));
            var proxy = Add("service", "NGINX Proxy Manager", new()
            {
                ["purpose"] = "Leitet Adressen von außen an die Services weiter", ["server"] = Ref(nas), ["ports"] = "80, 443, 81 (Verwaltung)",
                ["installKind"] = "dockerCompose", ["accessKind"] = "portForwarding", ["passwordManagerEntry"] = "NGINX Proxy Manager Admin",
            });
            Add("service", "Plex", new()
            {
                ["purpose"] = "Filme und Musik streamen", ["server"] = Ref(nas), ["ports"] = "32400", ["installKind"] = "dockerCompose",
                ["accessKind"] = "reverseProxy", ["reverseProxy"] = Ref(proxy), ["serviceAddress"] = "plex.muster.example",
                ["initialLogin"] = "Mit dem Plex-Konto anmelden, Claim-Token von plex.tv/claim", ["passwordManagerEntry"] = "Plex Admin",
            });
            Add("techDevice", "Fernseher Wohnzimmer", new()
            {
                ["techDeviceKind"] = "tv", ["makeModel"] = "LG OLED55C3", ["serialNumber"] = "308KRAB12345", ["installedAt"] = "Wohnzimmer, TV-Board",
                ["connectionKind"] = "wifi", ["network"] = Ref(homeNetwork), ["ipAddress"] = "192.168.178.50", ["operatingSystem"] = "webOS 23",
                ["retailer"] = "MediaMarkt", ["purchaseDate"] = Date(-300), ["purchasePrice"] = "1399.00", ["statutoryWarrantyUntil"] = Date(430),
            });
            Add("techDevice", "Smart Speaker Küche", new()
            {
                ["techDeviceKind"] = "smartSpeaker", ["makeModel"] = "Google Nest Mini", ["installedAt"] = "Küche, Fensterbank",
                ["connectionKind"] = "wifi", ["network"] = Ref(iotNetwork), ["manufacturerAccount"] = Ref(google),
            });
            Add("techDevice", "Stereoanlage", new()
            {
                ["techDeviceKind"] = "audio", ["makeModel"] = "Denon PMA-600NE mit Canton GLE 50", ["installedAt"] = "Wohnzimmer, Sideboard",
                ["connectionKind"] = "none",
            });
        }

        private static string Ref(DocObject item) => item.Id.ToString();

        private string Date(int days) => FieldValues.FromDate(_today.AddDays(days));

        private DocObject Add(string typeKey, string title, Dictionary<string, string> fields, DateOnly? expires = null, bool privately = false,
            string? notes = null, Dictionary<string, Guid>? locations = null)
        {
            var type = MyDocsCatalog.Find(typeKey) ?? throw new InvalidOperationException($"Typ {typeKey} führt myDocs nicht.");
            var data = new ObjectData { Title = title, Fields = fields, ExpiresOn = expires, Notes = notes };
            var errors = MyDocsCatalog.Validate(type, data);
            if (errors.Count > 0)
            {
                throw new InvalidOperationException($"Testdaten {typeKey} „{title}“: {string.Join(", ", errors.Select(e => $"{e.Key}={e.Value}"))}");
            }

            var item = new DocObject
            {
                Id = Guid.CreateVersion7(),
                TypeKey = type.Key,
                SchemaVersion = type.SchemaVersion,
                Title = title,
                Fields = new(fields, StringComparer.Ordinal),
                Locations = locations ?? [],
                Notes = notes is null ? Marker : $"{notes}\n\n{Marker}",
                ExpiresOn = expires,
                OwnerPersonId = privately ? person.Id : null,
                ResponsiblePersonId = person.Id,
                LifecycleState = Lifecycle.InitialState(type.Key),
                MyLifeSync = type.MyLifeRelevant,
                CreatedAt = now,
                CreatedBy = userId,
                UpdatedAt = now,
            };
            Items.Add(item);
            return item;
        }

        private static void State(DocObject item, string state, DateOnly? date = null, DocObject? replacedBy = null)
        {
            item.LifecycleState = state;
            item.LifecycleDate = Lifecycle.NeedsDate(state) ? date : null;
            item.ReplacedById = replacedBy?.Id;
        }
    }
}
