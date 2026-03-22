using System;
using System.IO;

class Program
{
    static void Main()
    {
        string[] folders = { "Auth", "Common", "Communication", "Company", "Customer" };
        foreach(var f in folders)
        {
            string dir = Path.Combine("Presentation", "Api", "Controllers", f);
            if (!Directory.Exists(dir)) continue;
            
            var files = Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories);
            foreach(var file in files)
            {
                string text = File.ReadAllText(file);
                bool changed = false;
                
                int index = 0;
                while((index = text.IndexOf("Task<IActionResult>")) != -1)
                {
                    int apiResIdx = text.IndexOf("ApiResponse<", index);
                    if (apiResIdx != -1)
                    {
                        int startT = apiResIdx + 12;
                        int endT = startT;
                        int bracketCount = 1;
                        while(endT < text.Length && bracketCount > 0)
                        {
                            if (text[endT] == '<') bracketCount++;
                            else if (text[endT] == '>') bracketCount--;
                            endT++;
                        }
                        
                        if (bracketCount == 0)
                        {
                            string tType = text.Substring(startT, endT - startT - 1);
                            
                            // Check if the type contains "?" (like ApiResponse<MyDto?>), it might be inside Ok()
                            // If tType is fine, do replacement
                            string rep = "Task<ActionResult<ApiResponse<" + tType + ">>>";
                            text = text.Substring(0, index) + rep + text.Substring(index + 19);
                            changed = true;
                            continue;
                        }
                    }
                    // if it fails to find, we just break to prevent infinite loop if we don't increment properly, 
                    // but we replace "Task<IActionResult>" so it will naturally not find the same one again.
                    break; 
                }
                
                if (changed) {
                    File.WriteAllText(file, text);
                    Console.WriteLine("Updated: " + file);
                }
            }
        }
    }
}
