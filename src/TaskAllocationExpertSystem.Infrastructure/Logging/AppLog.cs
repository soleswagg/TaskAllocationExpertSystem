namespace TaskAllocationExpertSystem.Infrastructure;
public static class AppLog {
 static readonly object Gate=new();
 public static void Write(string message) {
  try {lock(Gate) {var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TaskAllocationExpertSystem","logs");Directory.CreateDirectory(dir);File.AppendAllText(Path.Combine(dir,DateTime.Today.ToString("yyyy-MM-dd")+".log"),$"{DateTime.UtcNow:O} {message}\n");}}catch(IOException) { }
 }
}
