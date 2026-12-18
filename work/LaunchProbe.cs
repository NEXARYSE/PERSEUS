using System;
using System.IO;
class LaunchProbe {
    static void Main() {
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"launch-verified.txt"),"started");
    }
}
