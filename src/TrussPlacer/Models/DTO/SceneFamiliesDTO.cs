using Newtonsoft.Json;

using System.Collections.Generic;

namespace TrussPlacer.Models.DTO
{
    internal class SceneFamiliesDTO
    {
        [JsonProperty("framing")]
        public List<FamilyItemDTO> Framing { get; set; }

        [JsonProperty("columns")]
        public List<FamilyItemDTO> Columns { get; set; }

        public SceneFamiliesDTO()
        {
            Framing = new List<FamilyItemDTO>();
            Columns = new List<FamilyItemDTO>();
        }
    }
}
