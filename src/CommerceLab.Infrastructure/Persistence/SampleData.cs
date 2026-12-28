using CommerceLab.Domain;

namespace CommerceLab.Infrastructure.Persistence;

/// <summary>Invented products and people. The email addresses use the reserved example.com domain.</summary>
internal static class SampleData
{
    public static IEnumerable<Product> CreateProducts()
    {
        (string Name, string Brand, string Category, string Color, string Hex, decimal Price, bool New, int Sold, string Description)[] rows =
        [
            ("Linen Tint", "Aurel", "Face", "Sand", "#EBD9C7", 32.00m, false, 48, "Sheer tint with a soft matte finish."),
            ("Linen Tint", "Aurel", "Face", "Umber", "#BE9071", 32.00m, false, 61, "Sheer tint with a soft matte finish."),
            ("Second Skin Concealer", "Aurel", "Face", "Honey", "#E4B979", 24.50m, true, 12, "Creamy cover that stays put all day."),
            ("Velvet Setting Powder", "Norrland", "Face", "Porcelain", "#F3E9E0", 28.00m, false, 35, "Fine loose powder that blurs without weight."),
            ("Sunlit Bronzer", "Norrland", "Face", "Terracotta", "#B5683F", 36.00m, false, 27, "Warm pressed bronzer for a slow build."),
            ("Petal Blush", "Marelle", "Face", "Rosewood", "#C2737A", 26.00m, true, 19, "Buildable cream blush in a glass pot."),
            ("Satin Lipstick", "Marelle", "Lips", "Vermilion", "#DB3916", 22.00m, false, 83, "Full colour in one pass, with a satin finish."),
            ("Satin Lipstick", "Marelle", "Lips", "Mulberry", "#7B2742", 22.00m, false, 57, "Full colour in one pass, with a satin finish."),
            ("Glass Lip Oil", "Aurel", "Lips", "Clear", "#F6D9CF", 18.00m, true, 44, "Cushiony oil with a high shine."),
            ("Precision Lip Pencil", "Norrland", "Lips", "Nutmeg", "#8A4B3A", 14.00m, false, 22, "Firm pencil that sharpens to a clean point."),
            ("Ink Eyeliner", "Norrland", "Eyes", "Black", "#1C1A1D", 19.50m, false, 74, "Felt tip liner that dries in seconds."),
            ("Meadow Shadow", "Marelle", "Eyes", "Moss", "#84A614", 16.00m, true, 9, "Single pressed shadow with a metallic glint."),
            ("Dusk Shadow Quad", "Marelle", "Eyes", "Plum", "#5D3A5A", 42.00m, false, 31, "Four shades that go from office to evening."),
            ("Lift Mascara", "Aurel", "Eyes", "Black", "#1C1A1D", 25.00m, false, 92, "Curved brush, clean lift, no flakes."),
            ("Morning Cleanser", "Norrland", "Skincare", "Milk", "#F8F4EC", 21.00m, false, 66, "Gentle gel cleanser for every day."),
            ("Barrier Cream", "Norrland", "Skincare", "Ivory", "#F4EDDD", 38.00m, false, 71, "Rich ceramide cream for dry skin."),
            ("Bright Serum", "Aurel", "Skincare", "Amber", "#E09F3E", 54.00m, true, 26, "Stable vitamin C in a light base."),
            ("Overnight Mask", "Marelle", "Skincare", "Lavender", "#B9A6D3", 34.00m, false, 15, "Leave-on mask to wake up to softer skin."),
            ("Everyday Sunscreen SPF 50", "Norrland", "Skincare", "White", "#FAFAF7", 29.00m, true, 38, "Lightweight daily protection, no white cast."),
            ("Foundation Brush", "Aurel", "Tools", "Walnut", "#6B4A35", 31.00m, false, 20, "Dense, rounded brush with a walnut handle."),
        ];

        return rows.Select((row, index) => new Product
        {
            Sku = $"{row.Brand[..3].ToUpperInvariant()}-{index + 1:000}",
            Name = row.Name,
            Brand = row.Brand,
            Category = row.Category,
            Color = row.Color,
            ColorHex = row.Hex,
            Price = row.Price,
            IsNewArrival = row.New,
            OrderCount = row.Sold,
            Description = row.Description,
        });
    }

    public static IEnumerable<Customer> CreateCustomers()
    {
        (string First, string Last, string City, string State, string PostalCode, string Country, double Latitude, double Longitude)[] rows =
        [
            ("Avery", "Stone", "New York", "NY", "10001", "US", 40.7506, -73.9972),
            ("Jordan", "Reyes", "Jersey City", "NJ", "07302", "US", 40.7195, -74.0431),
            ("Morgan", "Ellis", "Philadelphia", "PA", "19103", "US", 39.9529, -75.1743),
            ("Riley", "Chen", "Boston", "MA", "02108", "US", 42.3575, -71.0636),
            ("Casey", "Novak", "Chicago", "IL", "60601", "US", 41.8853, -87.6221),
            ("Quinn", "Baptiste", "Toronto", "ON", "M5H 2N2", "CA", 43.6510, -79.3835),
            ("Rowan", "Lefebvre", "Paris", "IDF", "75002", "FR", 48.8686, 2.3411),
            ("Skyler", "Whitlock", "London", "LND", "EC1A 1BB", "GB", 51.5201, -0.0976),
            ("Emery", "Ionescu", "Bucharest", "B", "010011", "RO", 44.4396, 26.0963),
        ];

        return rows.Select(row => new Customer
        {
            FirstName = row.First,
            LastName = row.Last,
            Email = $"{row.First}.{row.Last}@example.com".ToLowerInvariant(),
            City = row.City,
            State = row.State,
            PostalCode = row.PostalCode,
            CountryCode = row.Country,
            Latitude = row.Latitude,
            Longitude = row.Longitude,
        });
    }
}
