using System.Text.Json;
using System.Text.Json.Serialization;

namespace wtf.pana.usage;


record Snapshot(string Action,int Preview,int X,int Y,int Height,double Scale,Reading[] Live,string Prediction){
 public string Encode()=>JsonSerializer.Serialize(this,Wire.Default.Snapshot);
 public static Snapshot Decode(string line)=>JsonSerializer.Deserialize(line,Wire.Default.Snapshot);
}

[JsonSerializable(typeof(Snapshot))]
internal partial class Wire:JsonSerializerContext {}
