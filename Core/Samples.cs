namespace wtf.pana.usage;

static class Samples {
 public static readonly string[] Labels=["Live","Full","Low","5h empty","Week empty","Both empty","Banked","No weekly","Two providers","Offline","All six"];
 public static Reading[] Make(int mode){
  long now=DateTimeOffset.Now.ToUnixTimeSeconds();
  Limit Short(int n)=>new("5-hour",n,now+5400);
  Limit Week(int n)=>new("Weekly",n,now+250000);
  int a=mode switch{1=>100,2=>8,3 or 5=>0,_=>72};
  int b=mode switch{1=>100,4 or 5=>0,_=>36};
  return [
   mode==9?new(State:"Refresh failed"):new(Short(a),mode==7?null:Week(b),State:"Sample",Bank:mode is 6 or 8 or 10?3:0),
   new(Short(0),Week(64),State:"Sample"),
   new(Short(57),Week(80),"Sample",Extra:[new("Monthly",88,now+700000)]),
   new(new("Auto",43,now+90000),new("API",22,now+90000),"Sample"),
   new(Short(23),Week(17),"Sample"),
   new(Short(81),Week(32),"Sample")
  ];
 }
}
