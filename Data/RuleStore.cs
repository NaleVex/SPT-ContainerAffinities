using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Comfort.Common;
using ContainerFilterLists.Services;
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
                Dictionary<string, FilterNodeState> nodes = FindNodesUnlocked(containerId);
                return nodes != null && nodes.Count > 0;
            }
        }

        public IReadOnlyDictionary<string, FilterNodeState> GetNodes(string containerId)
        {
            lock (_sync)
            {
                Dictionary<string, FilterNodeState> nodes = FindNodesUnlocked(containerId);
                if (nodes == null)
                {
                    return new Dictionary<string, FilterNodeState>();
                }

                return new Dictionary<string, FilterNodeState>(nodes);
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
                string profileId = InventoryLocator.GetActiveProfileId();
                Dictionary<string, ContainerRules> target = GetWritableContainerMapUnlocked(profileId);

                // Always clear legacy flat entry so profile-scoped data owns this container.
                _data.LegacyContainers?.Remove(containerId);

                if (nodes == null || nodes.Count == 0)
                {
                    target.Remove(containerId);
                }
                else
                {
                    target[containerId] = new ContainerRules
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
                bool removed = false;
                string profileId = InventoryLocator.GetActiveProfileId();
                if (!string.IsNullOrEmpty(profileId)
                    && _data.Profiles.TryGetValue(profileId, out ProfileRules profile)
                    && profile.Containers != null)
                {
                    removed |= profile.Containers.Remove(containerId);
                }

                if (_data.LegacyContainers != null)
                {
                    removed |= _data.LegacyContainers.Remove(containerId);
                }

                if (!removed)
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
                var ids = new HashSet<string>();
                string profileId = InventoryLocator.GetActiveProfileId();
                if (!string.IsNullOrEmpty(profileId)
                    && _data.Profiles.TryGetValue(profileId, out ProfileRules profile)
                    && profile.Containers != null)
                {
                    foreach (string id in profile.Containers.Keys)
                    {
                        ids.Add(id);
                    }
                }

                if (_data.LegacyContainers != null)
                {
                    foreach (string id in _data.LegacyContainers.Keys)
                    {
                        ids.Add(id);
                    }
                }

                return ids.ToList();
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
                changed |= PruneHandbookInMapUnlocked(_data.LegacyContainers, handbook);

                foreach (ProfileRules profile in _data.Profiles.Values)
                {
                    changed |= PruneHandbookInMapUnlocked(profile.Containers, handbook);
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

        /// <summary>
        /// Remove affinity entries for containers missing from the current profile stash only.
        /// Never touches other profiles (switching characters must not wipe their rules).
        /// </summary>
        public void PruneMissingContainers(HashSet<string> existingIds)
        {
            if (existingIds == null)
            {
                return;
            }

            string profileId = InventoryLocator.GetActiveProfileId();
            if (string.IsNullOrEmpty(profileId))
            {
                // Without a profile id, skip container prune — safer than wiping shared/legacy rules.
                return;
            }

            bool changed = false;
            lock (_sync)
            {
                // Claim any legacy entries that belong to this stash into the profile bucket.
                if (_data.LegacyContainers != null && _data.LegacyContainers.Count > 0)
                {
                    ProfileRules profile = GetOrCreateProfileUnlocked(profileId);
                    foreach (string id in _data.LegacyContainers.Keys.ToList())
                    {
                        if (!existingIds.Contains(id))
                        {
                            continue;
                        }

                        if (!profile.Containers.ContainsKey(id))
                        {
                            profile.Containers[id] = _data.LegacyContainers[id];
                        }

                        _data.LegacyContainers.Remove(id);
                        changed = true;
                    }
                }

                if (_data.Profiles.TryGetValue(profileId, out ProfileRules current)
                    && current.Containers != null)
                {
                    foreach (string id in current.Containers.Keys.ToList())
                    {
                        if (!existingIds.Contains(id))
                        {
                            current.Containers.Remove(id);
                            changed = true;
                        }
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

        private Dictionary<string, FilterNodeState> FindNodesUnlocked(string containerId)
        {
            string profileId = InventoryLocator.GetActiveProfileId();
            if (!string.IsNullOrEmpty(profileId)
                && _data.Profiles.TryGetValue(profileId, out ProfileRules profile)
                && profile.Containers != null
                && profile.Containers.TryGetValue(containerId, out ContainerRules profileRules)
                && profileRules.Nodes != null
                && profileRules.Nodes.Count > 0)
            {
                return profileRules.Nodes;
            }

            if (_data.LegacyContainers != null
                && _data.LegacyContainers.TryGetValue(containerId, out ContainerRules legacyRules)
                && legacyRules.Nodes != null
                && legacyRules.Nodes.Count > 0)
            {
                return legacyRules.Nodes;
            }

            return null;
        }

        private Dictionary<string, ContainerRules> GetWritableContainerMapUnlocked(string profileId)
        {
            if (!string.IsNullOrEmpty(profileId))
            {
                return GetOrCreateProfileUnlocked(profileId).Containers;
            }

            // Fallback when profile id is unavailable: keep writing legacy flat map.
            if (_data.LegacyContainers == null)
            {
                _data.LegacyContainers = new Dictionary<string, ContainerRules>();
            }

            return _data.LegacyContainers;
        }

        private ProfileRules GetOrCreateProfileUnlocked(string profileId)
        {
            if (!_data.Profiles.TryGetValue(profileId, out ProfileRules profile) || profile == null)
            {
                profile = new ProfileRules();
                _data.Profiles[profileId] = profile;
            }

            if (profile.Containers == null)
            {
                profile.Containers = new Dictionary<string, ContainerRules>();
            }

            return profile;
        }

        private static bool PruneHandbookInMapUnlocked(
            Dictionary<string, ContainerRules> map,
            Handbook handbook)
        {
            if (map == null || map.Count == 0)
            {
                return false;
            }

            bool changed = false;
            foreach (string containerId in map.Keys.ToList())
            {
                ContainerRules rules = map[containerId];
                if (rules.Nodes == null || rules.Nodes.Count == 0)
                {
                    map.Remove(containerId);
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
                    map.Remove(containerId);
                    changed = true;
                }
            }

            return changed;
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
                    NormalizeLoadedUnlocked();
                }
                catch (Exception ex)
                {
                    Plugin.Log?.LogError($"Failed to load filter rules: {ex}");
                    _data = new RuleFile();
                }
            }
        }

        private void NormalizeLoadedUnlocked()
        {
            if (_data.Profiles == null)
            {
                _data.Profiles = new Dictionary<string, ProfileRules>();
            }

            // v1 files used flat "containers". Keep as legacy fallback.
            if (_data.LegacyContainers == null)
            {
                _data.LegacyContainers = new Dictionary<string, ContainerRules>();
            }

            foreach (ProfileRules profile in _data.Profiles.Values)
            {
                if (profile.Containers == null)
                {
                    profile.Containers = new Dictionary<string, ContainerRules>();
                }

                EnsureNodesUnlocked(profile.Containers);
            }

            EnsureNodesUnlocked(_data.LegacyContainers);

            if (_data.Version < 2)
            {
                _data.Version = 2;
            }
        }

        private static void EnsureNodesUnlocked(Dictionary<string, ContainerRules> map)
        {
            if (map == null)
            {
                return;
            }

            foreach (ContainerRules rules in map.Values)
            {
                if (rules.Nodes == null)
                {
                    rules.Nodes = new Dictionary<string, FilterNodeState>();
                }
            }
        }

        private void SaveUnlocked()
        {
            try
            {
                _data.Version = 2;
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
            public int Version { get; set; } = 2;

            /// <summary>Per-profile affinity maps (v2).</summary>
            [JsonProperty("profiles")]
            public Dictionary<string, ProfileRules> Profiles { get; set; } = new Dictionary<string, ProfileRules>();

            /// <summary>
            /// Pre-v2 flat container map. Still readable as fallback; claimed into a profile on stash prune.
            /// JsonProperty name stays "containers" for backward compatibility.
            /// </summary>
            [JsonProperty("containers")]
            public Dictionary<string, ContainerRules> LegacyContainers { get; set; } = new Dictionary<string, ContainerRules>();
        }

        private sealed class ProfileRules
        {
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
