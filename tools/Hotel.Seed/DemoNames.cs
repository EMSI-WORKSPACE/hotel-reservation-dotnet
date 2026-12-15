// Fictitious people for the demo data (names, nationalities, addresses, phone formats).
internal static class DemoNames
{
    public sealed record Origin(
        string Nationalite,
        string[] Prenoms,
        string[] Noms,
        string[] Villes,
        string[] Rues,
        string PhonePrefix,
        bool UsesCin);

    public static readonly Origin Maroc = new("Marocaine",
        ["Youssef", "Fatima Zahra", "Mohamed", "Khadija", "Omar", "Salma", "Hamza", "Imane", "Mehdi", "Nadia", "Anas",
         "Houda", "Karim", "Meryem", "Ayoub", "Sanaa", "Rachid", "Laila", "Adil", "Zineb", "Othmane", "Hajar",
         "Ilyas", "Soukaina", "Amine", "Kenza", "Reda", "Ghita", "Yassine", "Nour"],
        ["Alaoui", "Bennani", "El Amrani", "Tazi", "Berrada", "Chraibi", "El Idrissi", "Benjelloun", "Lahlou",
         "Ouazzani", "Benkirane", "El Fassi", "Sqalli", "Kettani", "Bouzidi", "Naciri", "Amrani", "Zouhair",
         "El Mansouri", "Bakkali", "Haddad", "Filali", "Skalli", "Jaidi", "Cherkaoui"],
        ["Casablanca", "Rabat", "Fès", "Tanger", "Agadir", "Meknès", "Oujda", "Tétouan", "Kénitra", "El Jadida"],
        ["Bd Mohammed V", "Av. Hassan II", "Rue Ibn Battouta", "Bd Zerktouni", "Av. des FAR", "Rue Allal Ben Abdellah",
         "Bd Anfa", "Rue de la Liberté", "Av. Mohammed VI", "Rue Oued Fès"],
        "+212 6", true);

    public static readonly Origin France = new("Française",
        ["Camille", "Louis", "Chloé", "Hugo", "Manon", "Lucas", "Léa", "Thomas", "Julie", "Antoine"],
        ["Martin", "Bernard", "Dubois", "Lefèvre", "Moreau", "Laurent", "Girard", "Roux", "Fournier", "Mercier"],
        ["Paris", "Lyon", "Marseille", "Bordeaux", "Toulouse", "Nantes"],
        ["rue de la République", "avenue Victor Hugo", "boulevard Voltaire", "rue Nationale", "rue des Lilas"],
        "+33 6", false);

    public static readonly Origin Espagne = new("Espagnole",
        ["Lucía", "Javier", "Carmen", "Pablo", "Sofía", "Diego", "Elena", "Alejandro"],
        ["García", "Fernández", "López", "Martínez", "Sánchez", "Romero", "Navarro", "Torres"],
        ["Madrid", "Barcelona", "Sevilla", "Valencia", "Málaga"],
        ["Calle Mayor", "Gran Vía", "Calle de Alcalá", "Paseo de Gracia", "Avenida de la Constitución"],
        "+34 6", false);

    public static readonly Origin RoyaumeUni = new("Britannique",
        ["Oliver", "Emily", "James", "Charlotte", "Harry", "Sophie", "George", "Amelia"],
        ["Smith", "Johnson", "Brown", "Taylor", "Wilson", "Davies", "Evans", "Clarke"],
        ["London", "Manchester", "Bristol", "Edinburgh", "Leeds"],
        ["High Street", "Station Road", "Church Lane", "Victoria Road", "Park Avenue"],
        "+44 7", false);

    public static readonly Origin Allemagne = new("Allemande",
        ["Lukas", "Anna", "Felix", "Lena", "Jonas", "Mia", "Paul", "Hannah"],
        ["Müller", "Schmidt", "Schneider", "Fischer", "Weber", "Wagner", "Becker", "Hoffmann"],
        ["Berlin", "München", "Hamburg", "Köln", "Frankfurt"],
        ["Hauptstraße", "Bahnhofstraße", "Gartenstraße", "Schillerstraße", "Lindenallee"],
        "+49 15", false);

    // Mostly Moroccan guests, some European ones
    public static Origin PickOrigin(Random rng) => rng.Next(100) switch
    {
        < 62 => Maroc,
        < 77 => France,
        < 85 => Espagne,
        < 93 => RoyaumeUni,
        _ => Allemagne
    };

    // "Fatima Zahra" + "El Amrani" -> "fatima.zahra.el-amrani"
    public static string EmailLocalPart(string prenom, string nom)
    {
        static string Clean(string s)
        {
            var formD = s.ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD);
            var chars = formD.Where(c =>
                System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) !=
                System.Globalization.UnicodeCategory.NonSpacingMark);
            return new string(chars.ToArray()).Replace("ß", "ss").Replace(' ', '-');
        }

        return $"{Clean(prenom).Replace('-', '.')}.{Clean(nom)}";
    }

    public static string Phone(Origin o, Random rng) =>
        $"{o.PhonePrefix}{rng.Next(10, 99)} {rng.Next(10, 99)} {rng.Next(10, 99)} {rng.Next(10, 99)}";

    // Moroccan CIN (1-2 letters + 6 digits) or a passport number for foreigners
    public static string Identity(Origin o, Random rng)
    {
        const string letters = "ABCDEFGHJKLMNPRSTUVWXYZ";
        char L() => letters[rng.Next(letters.Length)];
        return o.UsesCin
            ? (rng.Next(2) == 0 ? $"{L()}{rng.Next(100000, 999999)}" : $"{L()}{L()}{rng.Next(100000, 999999)}")
            : $"{L()}{L()}{rng.Next(1000000, 9999999)}";
    }

    public static string Address(Origin o, Random rng) =>
        $"{rng.Next(1, 180)} {o.Rues[rng.Next(o.Rues.Length)]}, {o.Villes[rng.Next(o.Villes.Length)]}";
}
