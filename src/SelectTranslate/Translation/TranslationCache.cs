using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using SelectTranslate.Config;

namespace SelectTranslate.Translation;

public sealed class CacheItem
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

/// <summary>
/// In-memory LRU cache persisted to a small JSON file. Best effort: failures never break translation.
/// </summary>
public sealed class TranslationCache
{
    private readonly string _filePath;
    private readonly int _capacity;
    private readonly object _lock = new();
    private readonly object _saveLock = new();
    private readonly Dictionary<string, LinkedListNode<CacheItem>> _map = new();
    private readonly LinkedList<CacheItem> _lru = new();

    public TranslationCache(string filePath, int capacity = 500)
    {
        _filePath = filePath;
        _capacity = Math.Max(1, capacity);
        Load();
    }

    public string FilePath => _filePath;

    public int Count
    {
        get
        {
            lock (_lock)
            {
                return _map.Count;
            }
        }
    }

    public static string BuildKey(string? model, string? targetLanguage, string? promptTemplate, string text)
    {
        var promptVersion = Sha256Hex(promptTemplate ?? "")[..8];
        return Sha256Hex($"{model}|{targetLanguage}|{promptVersion}|{text}");
    }

    public bool TryGet(string key, out string value)
    {
        lock (_lock)
        {
            if (_map.TryGetValue(key, out var node))
            {
                _lru.Remove(node);
                _lru.AddFirst(node);
                value = node.Value.Value;
                return true;
            }
        }

        value = "";
        return false;
    }

    public void Put(string key, string value)
    {
        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(value))
        {
            return;
        }

        lock (_lock)
        {
            if (_map.TryGetValue(key, out var existing))
            {
                existing.Value.Value = value;
                _lru.Remove(existing);
                _lru.AddFirst(existing);
            }
            else
            {
                var node = new LinkedListNode<CacheItem>(new CacheItem { Key = key, Value = value });
                _lru.AddFirst(node);
                _map[key] = node;
            }

            while (_lru.Count > _capacity)
            {
                var last = _lru.Last;
                if (last == null)
                {
                    break;
                }

                _lru.RemoveLast();
                _map.Remove(last.Value.Key);
            }
        }

        SaveInBackground();
    }

    public void Clear()
    {
        lock (_lock)
        {
            _map.Clear();
            _lru.Clear();
        }

        SaveInBackground();
    }

    private void Load()
    {
        try
        {
            if (!File.Exists(_filePath))
            {
                return;
            }

            var json = File.ReadAllText(_filePath, Encoding.UTF8);
            var items = JsonSerializer.Deserialize(json, AppJsonContext.Default.ListCacheItem);
            if (items == null)
            {
                return;
            }

            lock (_lock)
            {
                foreach (var item in items)
                {
                    if (string.IsNullOrEmpty(item.Key) || string.IsNullOrEmpty(item.Value) || _map.ContainsKey(item.Key))
                    {
                        continue;
                    }

                    var node = new LinkedListNode<CacheItem>(item);
                    _lru.AddLast(node);
                    _map[item.Key] = node;
                }

                while (_lru.Count > _capacity)
                {
                    var last = _lru.Last;
                    if (last == null)
                    {
                        break;
                    }

                    _lru.RemoveLast();
                    _map.Remove(last.Value.Key);
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Warn("Failed to load translation cache: " + ex.Message);
        }
    }

    private void SaveInBackground()
    {
        List<CacheItem> snapshot;
        lock (_lock)
        {
            snapshot = _lru.Select(n => new CacheItem { Key = n.Key, Value = n.Value }).ToList();
        }

        _ = Task.Run(() =>
        {
            try
            {
                lock (_saveLock)
                {
                    var directory = Path.GetDirectoryName(_filePath);
                    if (!string.IsNullOrEmpty(directory))
                    {
                        Directory.CreateDirectory(directory);
                    }

                    var json = JsonSerializer.Serialize(snapshot, AppJsonContext.Default.ListCacheItem);
                    var tempPath = _filePath + ".tmp";
                    File.WriteAllText(tempPath, json, new UTF8Encoding(false));
                    File.Move(tempPath, _filePath, overwrite: true);
                }
            }
            catch (Exception ex)
            {
                LogService.Warn("Failed to save translation cache: " + ex.Message);
            }
        });
    }

    private static string Sha256Hex(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
