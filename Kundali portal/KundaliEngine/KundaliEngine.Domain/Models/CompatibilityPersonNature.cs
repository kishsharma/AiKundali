using System.Collections.Generic;

namespace KundaliEngine.Domain.Models
{
    /// <summary>
    /// Compact, knowledge-base-backed nature evidence for compatibility reports.
    /// These are traditional interpretive tendencies, not measured personality traits.
    /// </summary>
    public sealed class CompatibilityPersonNature
    {
        public string Name { get; set; } = string.Empty;
        public string LagnaSign { get; set; } = string.Empty;
        public string MoonSign { get; set; } = string.Empty;
        public string JanmaNakshatra { get; set; } = string.Empty;
        public int Pada { get; set; }
        public CompatibilityLagnaLordEvidence? LagnaLord { get; set; }
        public CompatibilitySignNature Lagna { get; set; } = new();
        public CompatibilitySignNature MoonRashi { get; set; } = new();
        public CompatibilityNakshatraNature Nakshatra { get; set; } = new();
    }

    public sealed class CompatibilityLagnaLordEvidence
    {
        public string Planet { get; set; } = string.Empty;
        public string Sign { get; set; } = string.Empty;
        public int House { get; set; }
        public string Strength { get; set; } = string.Empty;
    }

    public sealed class CompatibilitySignNature
    {
        public string Sign { get; set; } = string.Empty;
        public string Quality { get; set; } = string.Empty;
        public string Personality { get; set; } = string.Empty;
        public string Relationships { get; set; } = string.Empty;
        public List<string> Strengths { get; set; } = new();
        public List<string> GrowthAreas { get; set; } = new();
    }

    public sealed class CompatibilityNakshatraNature
    {
        public string Name { get; set; } = string.Empty;
        public string Nature { get; set; } = string.Empty;
        public string EmotionalNature { get; set; } = string.Empty;
        public string CommunicationStyle { get; set; } = string.Empty;
        public string DecisionMaking { get; set; } = string.Empty;
        public string Relationships { get; set; } = string.Empty;
        public List<string> PositiveTraits { get; set; } = new();
        public List<string> GrowthAreas { get; set; } = new();
    }
}
