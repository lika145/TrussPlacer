using Newtonsoft.Json;

using System.Collections.Generic;

namespace TrussPlacer.Models.DTO
{
    internal class TrussSceneDTO
    {
        [JsonProperty("format")]
        public string Format { get; set; }

        [JsonProperty("units")]
        public string Units { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("generatedAt")]
        public string GeneratedAt { get; set; }

        [JsonProperty("placementMode")]
        public string PlacementMode { get; set; }

        [JsonProperty("spanMm")]
        public double SpanMm { get; set; }

        [JsonProperty("heightMm")]
        public double HeightMm { get; set; }

        [JsonProperty("columnHeightMm")]
        public double ColumnHeightMm { get; set; }

        [JsonProperty("frameCount")]
        public int FrameCount { get; set; }

        [JsonProperty("frameStepMm")]
        public double FrameStepMm { get; set; }

        [JsonProperty("meta")]
        public Dictionary<string, string> Meta { get; set; }

        [JsonProperty("defaults")]
        public SceneDefaultsDTO Defaults { get; set; }

        [JsonProperty("families")]
        public SceneFamiliesDTO Families { get; set; }

        [JsonProperty("overrides")]
        public Dictionary<string, string> Overrides { get; set; }

        [JsonProperty("elements")]
        public List<SceneElementDTO> Elements { get; set; }

        public TrussSceneDTO()
        {
            Format = "trussplacer-scene/v2";
            Units = "mm";
            Meta = new Dictionary<string, string>();
            Defaults = new SceneDefaultsDTO();
            Families = new SceneFamiliesDTO();
            Overrides = new Dictionary<string, string>();
            Elements = new List<SceneElementDTO>();
        }
    }
}
