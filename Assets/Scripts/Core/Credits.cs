namespace HouseFlippin.Core
{
    /// <summary>One page of the Credits screen: a heading and its lines ("Role: Name" or plain text).</summary>
    public sealed class CreditSection
    {
        public string Title { get; }
        public string[] Lines { get; }

        public CreditSection(string title, params string[] lines)
        {
            Title = title;
            Lines = lines ?? new string[0];
        }
    }

    /// <summary>
    /// Who made the game and every third-party asset it ships with (see THIRD_PARTY_NOTICES.md, which
    /// has the licenses). Only assets the game uses are listed. Shown a page at a time in Credits.
    /// </summary>
    public static class Credits
    {
        public const string Developer = "Morgan Houston";
        public const string Publisher = "MM's Gaming Community LLC";

        public static readonly CreditSection[] Sections =
        {
            new CreditSection("House Flippin'",
                "Game Developer: " + Developer,
                "Publisher: " + Publisher,
                "\"Do a Flip!\" voice: " + Developer,
                "Made with Unity"),
            new CreditSection("Music",
                "\"Friendly Town\" (menus)",
                "\"Adventure Game Loop\" (gameplay)",
                "by Cyberwave-Orchestra, from Pixabay",
                "Pixabay Content License"),
            new CreditSection("Sound Effects",
                "Swoosh, cartoon explosion and impact, slide whistle,",
                "new level, fail trumpet, clock ticking and bubble pop",
                "by Universfield, from Pixabay",
                "Pixabay Content License"),
            new CreditSection("Characters and Pets",
                "Niko & Capyta, Teddy Kid Suit,",
                "Teddy Kid Suit 2099 and Kung Fu Pack",
                "by SKULLVERTEX",
                "Animals FREE by ithappy",
                "from the Unity Asset Store"),
            new CreditSection("The Town",
                "SimplePoly City - Low Poly Assets by VenCreations",
                "Suburban Structure Kit by Ferocious Industries",
                "from the Unity Asset Store",
                "Furniture Kit by Kenney (kenney.nl, CC0)"),
            new CreditSection("Fonts and Tools",
                "Lilita One by Juan Montoreano (SIL Open Font License)",
                "Liberation Sans by Red Hat (SIL Open Font License)",
                "Starter Assets: Third Person by Unity Technologies",
                "Input System, Cinemachine, TextMesh Pro and",
                "In-App Purchasing by Unity Technologies"),
            new CreditSection("Thank You",
                "Thanks for playing!",
                "Now go flip something."),
        };
    }
}
