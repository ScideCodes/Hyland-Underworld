using HylandUnderworld;
var timeline = new DrugDoseTimeline();
void Check(bool ok, string description) { if (!ok) throw new Exception(description); Console.WriteLine("PASS: " + description); }
timeline.Add("molly", 0, 180);
var first = timeline.Doses[0];
Check(first.Weight(0) == 0 && first.Weight(6) == 1, "First dose fades in");
timeline.Add("molly", 10, 180);
Check(first.Start == 0 && first.End == 180 && first.Weight(10) == 1, "Second dose does not restart or shorten first");
Check(timeline.Doses.Sum(d => d.Weight(10)) == 1, "No visual drop when redosing");
Check(timeline.Doses.Sum(d => d.Weight(13)) > 1, "New dose gradually adds strength");
Check(timeline.Doses.Sum(d => d.Weight(16)) == 2, "Two mature doses accumulate");
timeline.Add("lean", 20, 120);
Check(timeline.Doses.Count == 3 && first.Weight(20) == 1, "Different drug preserves existing doses");
timeline.Prune(140);
Check(timeline.Doses.Count == 2, "Each drug expires on its own timer");
timeline.Prune(180);
Check(timeline.Doses.Count == 1 && timeline.Doses[0].Start == 10, "Later dose outlasts first");
timeline.Clear();
Check(timeline.Doses.Count == 0, "Explicit cleanup removes all doses");
