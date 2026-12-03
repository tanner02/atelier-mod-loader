using System; using System.IO; using System.Threading;
class GameFixture { static void Main() { var root = AppDomain.CurrentDomain.BaseDirectory; File.WriteAllText(Path.Combine(root,"fixture-observed.txt"),File.ReadAllText(Path.Combine(root,"AtelierReslerianaRW_Data/StreamingAssets/test.txt"))); Thread.Sleep(2500); } }
