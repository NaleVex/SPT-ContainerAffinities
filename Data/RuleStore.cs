using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Comfort.Common;
using EFT.HandBook;
using Newtonsoft.Json;

namespace ContainerFilterLists.Data
{
    public sealed class RuleStore
    {
        private readonly string _path;
        private readonly object _sync = new object();
        private RuleFile _data = new RuleFile();

        public event Action Changed;

        public RuleStore(string configDir)
        {
            Directory.CreateDirectory(configDir);
            _path = Path.Combine(configDir, "com.funapple.containeraffinities.rules.json");

            // Migrate pre-release rules filename if present.
            string legacyPath = Path.Combine(configDir, "com.funapple.containerfilterlists.rules.json");
            try
            {
                if (!File.Exists(_path) && File.Exists(legacyPath))
                {
                    File.Copy(legacyPath, _path);
                }
            }
            catch
            {
                // ignored — Load() will start empty if copy failed
            }

            Load();
        }

        public bool HasRules(string containerId)
        {
            if (string.IsNullOrEmpty(containerId))
            {
                return false;
            }

            lock (_sync)
            {
                return _data.Containers.TryGetValue(containerId, out ContainerRules rules)
                    && rules.Nodes != null
                    && rules.Nodes.Count > 0;
            }
        }

        public IReadOnlyDictionary<string, FilterNodeState> GetNodes(string containerId)
        {
            lock (_sync)
            {
                if (!_data.Containers.TryGetValue(containerId, out ContainerRules rules) || rules.Nodes == null)
                {
                    return new Dictionary<string, FilterNodeState>();
                }

                return new Dictionary<string, FilterNodeState>(rules.Nodes);
            }
        }

        public void SetNodes(string containerId, Dictionary<string, FilterNodeState> nodes)
        {
            if (string.IsNullOrEmpty(containerId))
            {
                return;
            }

            lock (_sync)
            {
                if (nodes == null || nodes.Count == 0)
                {
                    _data.Containers.Remove(containerId);
                }
                else
                {
                    _data.Containers[containerId] = new ContainerRules
                    {
                        Nodes = new Dictionary<string, FilterNodeState>(nodes)
                    };
                }

                SaveUnlocked();
            }

            Changed?.Invoke();
        }

        public void Clear(string containerId)
        {
            if (string.IsNullOrEmpty(containerId))
            {
                return;
            }

            lock (_sync)
            {
                if (!_data.Containers.Remove(containerId))
                {
                    return;
                }

                SaveUnlocked();
            }

            Changed?.Invoke();
        }

        public IEnumerable<string> GetContainerIds()
        {
            lock (_sync)
            {
                return _data.Containers.Keys.ToList();
            }
        }

        public void PruneMissingHandbookNodes()
        {
            Handbook handbook = Singleton<Handbook>.Instance;
            if (handbook?.StructuredItems == null)
            {
                return;
            }

            bool changed = false;
            lock (_sync)
            {
                foreach (string containerId in _data.Containers.Keys.ToList())
                {
                    ContainerRules rules = _data.Containers[containerId];
                    if (rules.Nodes == null || rules.Nodes.Count == 0)
                    {
                        _data.Containers.Remove(containerId);
                        changed = true;
                        continue;
                    }

                    List<string> remove = rules.Nodes.Keys
                        .Where(id => handbook[id] == null)
                        .ToList();

                    foreach (string id in remove)
                    {
                        rules.Nodes.Remove(id);
                        changed = true;
                    }

                    if (rules.Nodes.Count == 0)
                    {
                        _data.Containers.Remove(containerId);
                        changed = true;
                    }
                }

                if (changed)
                {
                    SaveUnlocked();
                }
            }

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        public void PruneMissingContainers(HashSet<string> existingIds)
        {
            if (existingIds == null)
            {
                return;
            }

            bool changed = false;
            lock (_sync)
            {
                foreach (string id in _data.Containers.Keys.ToList())
                {
                    if (!existingIds.Contains(id))
                    {
                        _data.Containers.Remove(id);
                        changed = true;
                    }
                }

                if (changed)
                {
                    SaveUnlocked();
                }
            }

            if (changed)
            {
                Changed?.Invoke();
            }
        }

        private void Load()
        {
            lock (_sync)
            {
                try
                {
                    if (!File.Exists(_path))
                    {
                        _data = new RuleFile();
                        return;
                    }

                    string json = File.ReadAllText(_path);
                    RuleFile loaded = JsonConvert.DeserializeObject<RuleFile>(json);
                    _data = loaded ?? new RuleFile();
                    if (_data.Containers == null)
                    {
                        _data.Containers = new Dictionary<string, ContainerRules>();
                    }

                    foreach (ContainerRules rules in _data.Containers.Values)
                    {
                        if (rules.Nodes == null)
                        {
                            rules.Nodes = new Dictionary<string, FilterNodeState>();
                        }
                    }
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"Failed to load filter rules: {ex}");
                    _data = new RuleFile();
                }
            }
        }

        private void SaveUnlocked()
        {
            try
            {
                _data.Version = 1;
                string json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                File.WriteAllText(_path, json);
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError($"Failed to save filter rules: {ex}");
            }
        }

        private sealed class RuleFile
        {
            [JsonProperty("version")]
            public int Version { get; set; } = 1;

            [JsonProperty("containers")]
            public Dictionary<string, ContainerRules> Containers { get; set; } = new Dictionary<string, ContainerRules>();
        }

        private sealed class ContainerRules
        {
            [JsonProperty("nodes")]
            public Dictionary<string, FilterNodeState> Nodes { get; set; } = new Dictionary<string, FilterNodeState>();
        }
    }
}
