using Newtonsoft.Json;

namespace TrussPlacer.Models.DTO
{
    internal class FamilyItemDTO
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        public FamilyItemDTO()
        {
        }

        public FamilyItemDTO(string id, string name)
        {
            Id = id;
            Name = name;
        }
    }
}
