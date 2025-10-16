using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading;

class TagInfo
{
    public string Reader { get; set; }
    public int AntennaId { get; set; }
    public string EPC { get; set; }
    public string TID { get; set; }
    public DateTime LastSeen { get; set; }
}

class PipeClientApp
{
    const string PipeName = "rfid_multi_pipe";
    static Dictionary<string, TagInfo> currentTags = new();
    static object tagLock = new();

    static void Main()
    {
        Console.WriteLine("Connecting to pipe...");
        using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.In);
        client.Connect();
        Console.WriteLine("Connected to pipe.");

        using var reader = new StreamReader(client);

        // Start a thread to periodically check for removed tags
        new Thread(CheckForRemovedTags) { IsBackground = true }.Start();

        while (true)
        {
            string line = reader.ReadLine();
            if (!string.IsNullOrWhiteSpace(line))
            {
                try
                {
                    var tagData = JsonSerializer.Deserialize<TagInfo>(line);
                    tagData.LastSeen = DateTime.Now;

                    lock (tagLock)
                    {
                        currentTags[tagData.EPC] = tagData;
                    }

                    Console.WriteLine($"Tag seen: EPC={tagData.EPC}, TID={tagData.TID}, Antenna={tagData.AntennaId}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine("Failed to parse message: " + ex.Message);
                }
            }
        }
    }

    static void CheckForRemovedTags()
    {
        const int tagTimeoutSeconds = 5;

        while (true)
        {
            Thread.Sleep(1000);

            lock (tagLock)
            {
                var now = DateTime.Now;
                var removed = new List<string>();

                foreach (var tag in currentTags)
                {
                    if ((now - tag.Value.LastSeen).TotalSeconds > tagTimeoutSeconds)
                    {
                        removed.Add(tag.Key);
                    }
                }

                foreach (var epc in removed)
                {
                    Console.WriteLine($"Tag removed: EPC={epc}");
                    currentTags.Remove(epc);
                }
            }
        }
    }
}
