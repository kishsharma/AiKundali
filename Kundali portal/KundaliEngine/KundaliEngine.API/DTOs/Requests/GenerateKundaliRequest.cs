namespace KundaliEngine.API.DTOs.Requests
{
    public class GenerateKundaliRequest
    {
        public string Name { get; set; }

        public string? Surname { get; set; }

        public string? FatherName { get; set; }

        public string? MotherName { get; set; }

        public string? Gotra { get; set; }

        public string Gender { get; set; }

        public DateTime BirthDateTime { get; set; }

        public string BirthPlace { get; set; }

        // Optional for backwards compatibility. The API falls back to the user's saved preference.
        public string? Language { get; set; }

        public double Latitude { get; set; }

        public double Longitude { get; set; }
        public double TimeZoneOffset { get; set; } = 5.5;
    }
}
