using System;
using System.Collections.Generic;
using System.IO;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// The rapport topics the player has seen, kept in a small JSON file in the game's save folder so later runs prefer others. A file that
    /// cannot be read or written only means the game forgets; it never stops the run.
    /// </summary>
    public sealed class FileTopicMemory : ITopicMemory
    {
        [Serializable]
        private sealed class Save
        {
            public List<string> topics = new List<string>();
        }

        /// <summary>Where to keep the file instead of the save folder (tests).</summary>
        public static string PathOverride { get; set; }

        private static string FilePath => PathOverride ?? Path.Combine(Application.persistentDataPath, "chat_seen.json");

        public bool Contains(string topic) => Load().topics.Contains(topic);

        public void Add(string topic)
        {
            var save = Load();
            if (save.topics.Contains(topic)) return;
            save.topics.Add(topic);
            Write(save);
        }

        public void Clear() => Write(new Save());

        private static Save Load()
        {
            try
            {
                if (File.Exists(FilePath)) return JsonUtility.FromJson<Save>(File.ReadAllText(FilePath)) ?? new Save();
            }
            catch (Exception exception)
            {
                Debug.LogWarning("The seen chat topics could not be read: " + exception.Message);
            }
            return new Save();
        }

        private static void Write(Save save)
        {
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(save));
            }
            catch (Exception exception)
            {
                Debug.LogWarning("The seen chat topics could not be saved: " + exception.Message);
            }
        }
    }
}
