using Newtonsoft.Json;

namespace TrussPlacer.Models.DTO
{
    internal class SceneElementDTO
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("frameIndex")]
        public int FrameIndex { get; set; }

        [JsonProperty("kind")]
        public string Kind { get; set; }

        [JsonProperty("role")]
        public string Role { get; set; }

        [JsonProperty("familyId")]
        public string FamilyId { get; set; }

        [JsonProperty("lengthMm")]
        public double LengthMm { get; set; }

        [JsonProperty("start")]
        public XYZDTO Start { get; set; }

        [JsonProperty("end")]
        public XYZDTO End { get; set; }

        public SceneElementDTO()
        {
        }
    }
}
