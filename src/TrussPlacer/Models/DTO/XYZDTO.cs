using Newtonsoft.Json;

namespace TrussPlacer.Models.DTO
{
    internal class XYZDTO
    {
        [JsonProperty("x")]
        public double X { get; set; }

        [JsonProperty("y")]
        public double Y { get; set; }

        [JsonProperty("z")]
        public double Z { get; set; }

        public XYZDTO()
        {
        }

        public XYZDTO(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}
