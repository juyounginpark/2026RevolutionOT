using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class Spawn : MonoBehaviour
{
    [System.Serializable]
    public class PrefabEntry
    {
        public string entryName;
        public int weight;
    }

    [Header("CSV")]
    [Tooltip("CSV 파일. 양식: {이름},{가중치}")]
    public TextAsset csvFile;

    [Header("Prefab Database")]
    [Tooltip("TMP + SpriteRenderer로 구성된 프리팹 목록")]
    public GameObject[] prefabDatabase;

    [Header("Spawn Point")]
    [Tooltip("스폰 기준 위치")]
    public Transform spawnPoint;

    [Tooltip("스폰 X축 랜덤 범위 (기준 위치 ± 이 값)")]
    public float xRandomRange = 2f;

    public List<GameObject> SpawnedObjects { get; private set; } = new List<GameObject>();
    public bool IsSpawnComplete { get; private set; }


    void Start()
    {
        if (csvFile == null)        { Debug.LogError("[Spawn] CSV 파일 없음"); return; }
        if (prefabDatabase == null || prefabDatabase.Length == 0) { Debug.LogError("[Spawn] 프리팹 DB 없음"); return; }

        foreach (var entry in ParseCSV(csvFile.text))
            for (int i = 0; i < entry.weight; i++)
                SpawnOne(entry.entryName, prefabDatabase[Random.Range(0, prefabDatabase.Length)]);

        IsSpawnComplete = true;
    }

    // GameFlow가 다음 페이즈에서 호출 — passed 플레이어만 다시 스폰
    public void PrepareNextPhase(List<(string name, GameObject prefab)> players)
    {
        SpawnedObjects.Clear();
        IsSpawnComplete = false;

        foreach (var (name, prefab) in players)
            SpawnOne(name, prefab != null ? prefab : prefabDatabase[Random.Range(0, prefabDatabase.Length)]);

        IsSpawnComplete = true;
    }

List<PrefabEntry> ParseCSV(string text)
    {
        var entries = new List<PrefabEntry>();
        foreach (var line in text.Split('\n'))
        {
            string trimmed = line.Trim();
            if (string.IsNullOrEmpty(trimmed)) continue;
            string[] parts = trimmed.Split(',');
            if (parts.Length < 2) continue;
            string name = parts[0].Trim();
            if (string.IsNullOrEmpty(name)) continue;
            if (!int.TryParse(parts[1].Trim(), out int weight)) continue;
            entries.Add(new PrefabEntry { entryName = name, weight = weight });
        }
        return entries;
    }

    void SpawnOne(string entryName, GameObject prefab)
    {
        Vector3 basePos = spawnPoint != null ? spawnPoint.position : Vector3.zero;
        Vector3 spawnPos = basePos + new Vector3(Random.Range(-xRandomRange, xRandomRange), 0f, 0f);

        GameObject obj = Instantiate(prefab, spawnPos, Quaternion.identity);
        SpawnedObjects.Add(obj);

        // 원본 프리팹을 오브젝트 자체에 보관 (딕셔너리 키 소멸 문제 방지)
        obj.AddComponent<SpawnedMeta>().sourcePrefab = prefab;

        TextMeshPro tmp = obj.GetComponentInChildren<TextMeshPro>();
        if (tmp != null) tmp.text = entryName;

        TextMeshProUGUI tmpUI = obj.GetComponentInChildren<TextMeshProUGUI>();
        if (tmpUI != null) tmpUI.text = entryName;

        obj.name = entryName;
    }
}
