using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameFlow : MonoBehaviour
{
    [Header("References")]
    public Spawn spawner;
    public Transform doorTransform;

    [Header("Countdown UI")]
    public TextMeshProUGUI countdownText;

    [Header("Next Phase UI")]
    public RectTransform nextPhasePanel;
    [Tooltip("아이템을 직접 붙일 Canvas RectTransform (nextPhasePanel과 별도)")]
    public RectTransform itemCanvas;
    public float itemPadding = 10f;

    [Header("Settings")]
    public float moveSpeed = 2f;
    public float lineSpacing = 1f;
    public float blowSpeed = 8f;
    public float blowDuration = 0.5f;

    [Tooltip("페이즈 시작 시 각 개체의 기본 실패 확률 (%)")]
    [Range(0f, 100f)]
    public float failChance = 50f;

    [Tooltip("페이즈마다 failChance에 더해지는 증가량")]
    public float failChanceIncrement = 10f;

    public List<string> PassedNames { get; private set; } = new List<string>();
    public List<string> FailedNames { get; private set; } = new List<string>();

    private List<GameObject> _line = new List<GameObject>();
    private float _currentFailChance;

    private class PassedEntry
    {
        public string name;
        public Sprite sprite;
        public GameObject prefab;
    }
    private List<PassedEntry> _passedEntries = new List<PassedEntry>();

    void Start()
    {
        if (spawner == null)       { Debug.LogError("[GameFlow] Spawner 없음"); return; }
        if (doorTransform == null) { Debug.LogError("[GameFlow] Door Transform 없음"); return; }
        if (countdownText == null) { Debug.LogError("[GameFlow] Countdown Text 없음"); return; }

        countdownText.gameObject.SetActive(false);
        if (nextPhasePanel != null) nextPhasePanel.gameObject.SetActive(false);
        if (itemCanvas != null)    itemCanvas.gameObject.SetActive(false);

        _currentFailChance = failChance;
        StartCoroutine(GameRoutine());
    }

    void OnEnable()
    {
        DoorTrigger.OnEntered  += HandleDoor;
        Trick.OnPlayerTouched  += HandleTrick;
    }

    void OnDisable()
    {
        DoorTrigger.OnEntered  -= HandleDoor;
        Trick.OnPlayerTouched  -= HandleTrick;
    }

    void HandleTrick(GameObject obj)
    {
        if (!_line.Contains(obj)) return;

        // 스폰 시 미리 정해진 결과 확인
        var result = obj.GetComponent<TrickResult>();
        if (result == null || !result.willFail) return; // pass 개체는 무시

        _line.Remove(obj);
        FailedNames.Add(GetPlayerName(obj));

        foreach (var col in obj.GetComponentsInChildren<Collider2D>())
            col.enabled = false;

        StartCoroutine(BlowAway(obj));
    }

    void HandleDoor(GameObject obj)
    {
        if (!_line.Contains(obj)) return;
        _line.Remove(obj);

        var meta = obj.GetComponent<SpawnedMeta>();
        _passedEntries.Add(new PassedEntry
        {
            name   = GetPlayerName(obj),
            sprite = GetPlayerSprite(obj),
            prefab = meta != null ? meta.sourcePrefab : null
        });
        PassedNames.Add(_passedEntries[_passedEntries.Count - 1].name);

        Destroy(obj);
    }

    IEnumerator GameRoutine()
    {
        // Phase 1: Spawn.Start()가 이미 스폰함
        yield return new WaitUntil(() => spawner.IsSpawnComplete);

        while (true)
        {
            // 카운트다운
            yield return StartCoroutine(RunCountdown(5));

            // 스폰된 개체에 pass/fail 선결정 (최소 1명 pass 보장)
            _line = new List<GameObject>(spawner.SpawnedObjects);
            AssignResults(_line, _currentFailChance);
            yield return StartCoroutine(RunLine());

            // Next Phase 패널 표시
            ShowNextPhase();

            // 항상 클릭 대기 (1명이든 여럿이든)
            yield return new WaitUntil(() => Input.GetMouseButtonDown(0));

            // 패널 비우기
            ClearNextPhasePanel();
            nextPhasePanel.gameObject.SetActive(false);

            // 다음 페이즈 준비
            _currentFailChance = Mathf.Min(100f, _currentFailChance + failChanceIncrement);

            var nextPlayers = new List<(string, GameObject)>();
            foreach (var e in _passedEntries)
                nextPlayers.Add((e.name, e.prefab));

            // 최종 1명 이하 → 종료
            if (nextPlayers.Count <= 1)
                yield break;

            _passedEntries.Clear();
            PassedNames.Clear();
            FailedNames.Clear();

            spawner.PrepareNextPhase(nextPlayers);
            yield return new WaitUntil(() => spawner.IsSpawnComplete);
        }
    }

    // 스폰된 개체마다 pass/fail 선결정 — 반드시 1명 이상은 pass
    void AssignResults(List<GameObject> players, float chance)
    {
        bool anyPass = false;

        foreach (var obj in players)
        {
            var result = obj.GetComponent<TrickResult>() ?? obj.AddComponent<TrickResult>();
            result.willFail = Random.Range(0f, 100f) < chance;
            if (!result.willFail) anyPass = true;
        }

        // 아무도 pass가 없으면 랜덤 1명을 강제 pass
        if (!anyPass && players.Count > 0)
        {
            var forced = players[Random.Range(0, players.Count)];
            forced.GetComponent<TrickResult>().willFail = false;
        }
    }

    IEnumerator RunLine()
    {
        while (_line.Count > 0)
        {
            _line.RemoveAll(o => o == null);
            if (_line.Count == 0) break;

            bool restarted = false;
            for (int i = 0; i < _line.Count; i++)
            {
                if (_line[i] == null) continue;

                float targetX = i == 0
                    ? doorTransform.position.x
                    : _line[i - 1].transform.position.x;

                float currentX = _line[i].transform.position.x;
                float dist = Mathf.Abs(currentX - targetX);

                if (i == 0 || dist > lineSpacing)
                {
                    float newX = Mathf.MoveTowards(currentX, targetX, moveSpeed * Time.deltaTime);
                    _line[i].transform.position = new Vector3(newX, _line[i].transform.position.y, _line[i].transform.position.z);
                }

                // 선두가 Door X에 도달 → physics trigger 백업 판정
                if (i == 0 && dist <= 0.15f)
                {
                    HandleDoor(_line[0]);
                    restarted = true;
                    break;
                }
            }

            if (!restarted) yield return null;
        }
    }

    void ShowNextPhase()
    {
        if (nextPhasePanel == null) return;

        _passedEntries.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.Ordinal));
        nextPhasePanel.gameObject.SetActive(true);

        RectTransform container = itemCanvas != null ? itemCanvas : nextPhasePanel;
        container.gameObject.SetActive(true);

        int count = _passedEntries.Count;
        if (count == 0) return;

        float panelW = container.rect.width;
        float panelH = container.rect.height;

        // 한 줄로 나열 — 패널 높이 기준 정사각형 셀, 가로로 균등 배치
        float cellSize = (panelH - itemPadding * 2f) * 0.5f;
        float totalW   = count * cellSize + (count - 1) * itemPadding;

        // 전체 너비가 패널을 넘으면 셀 크기 축소
        if (totalW > panelW - itemPadding * 2f)
        {
            cellSize = (panelW - itemPadding * (count + 1)) / count;
            totalW   = panelW - itemPadding * 2f;
        }

        float startX = -totalW * 0.5f;

        for (int i = 0; i < count; i++)
        {
            PassedEntry entry = _passedEntries[i];

            // 셀 루트 — 패널 중앙 수평 정렬
            GameObject root = new GameObject(entry.name);
            root.transform.SetParent(container, false);
            RectTransform rt = root.AddComponent<RectTransform>();
            rt.anchorMin        = new Vector2(0.5f, 0.5f);
            rt.anchorMax        = new Vector2(0.5f, 0.5f);
            rt.pivot            = new Vector2(0.5f, 0.5f);
            rt.sizeDelta        = new Vector2(cellSize, cellSize);
            rt.anchoredPosition = new Vector2(
                startX + i * (cellSize + itemPadding) + cellSize * 0.5f,
                0f
            );

            float labelH = cellSize * 0.22f;
            float imgH   = cellSize - labelH;

            // 스프라이트 — 셀 중앙 기준 상단
            GameObject imgObj = new GameObject("Sprite");
            imgObj.transform.SetParent(root.transform, false);
            RectTransform imgRt = imgObj.AddComponent<RectTransform>();
            imgRt.anchorMin        = new Vector2(0.5f, 0.5f);
            imgRt.anchorMax        = new Vector2(0.5f, 0.5f);
            imgRt.pivot            = new Vector2(0.5f, 0.5f);
            imgRt.sizeDelta        = new Vector2(cellSize, imgH);
            imgRt.anchoredPosition = new Vector2(0, labelH * 0.5f);
            Image img = imgObj.AddComponent<Image>();
            img.type           = Image.Type.Simple;
            img.preserveAspect = true;
            if (entry.sprite != null) img.sprite = entry.sprite;

            // 이름 라벨 — 셀 하단
            GameObject labelObj = new GameObject("Label");
            labelObj.transform.SetParent(root.transform, false);
            RectTransform labelRt = labelObj.AddComponent<RectTransform>();
            labelRt.anchorMin        = new Vector2(0.5f, 0.5f);
            labelRt.anchorMax        = new Vector2(0.5f, 0.5f);
            labelRt.pivot            = new Vector2(0.5f, 0.5f);
            labelRt.sizeDelta        = new Vector2(cellSize, labelH);
            labelRt.anchoredPosition = new Vector2(0, -(imgH * 0.5f));
            TextMeshProUGUI label = labelObj.AddComponent<TextMeshProUGUI>();
            label.text             = entry.name;
            label.alignment        = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin      = 4f;
            label.fontSizeMax      = 36f;
        }
    }

    void ClearNextPhasePanel()
    {
        RectTransform container = itemCanvas != null ? itemCanvas : nextPhasePanel;
        if (container == null) return;
        foreach (Transform child in container)
            Destroy(child.gameObject);
        container.gameObject.SetActive(false);
    }

    IEnumerator RunCountdown(int seconds)
    {
        countdownText.gameObject.SetActive(true);
        for (int i = seconds; i > 0; i--)
        {
            countdownText.text = i.ToString();
            yield return new WaitForSeconds(1f);
        }
        countdownText.text = "GO!";
        yield return new WaitForSeconds(0.5f);
        countdownText.gameObject.SetActive(false);
    }

    IEnumerator BlowAway(GameObject obj)
    {
        Vector3 blowDir = new Vector3(Random.Range(-1f, 1f), 1.5f, 0f).normalized;
        float elapsed = 0f;
        while (elapsed < blowDuration && obj != null)
        {
            obj.transform.position += blowDir * blowSpeed * Time.deltaTime;
            elapsed += Time.deltaTime;
            yield return null;
        }
        if (obj != null) Destroy(obj);
    }

    string GetPlayerName(GameObject obj)
    {
        var tmp = obj.GetComponentInChildren<TextMeshPro>();
        if (tmp != null) return tmp.text;
        var tmpUI = obj.GetComponentInChildren<TextMeshProUGUI>();
        if (tmpUI != null) return tmpUI.text;
        return obj.name;
    }

    Sprite GetPlayerSprite(GameObject obj)
    {
        var sr = obj.GetComponentInChildren<SpriteRenderer>();
        return sr != null ? sr.sprite : null;
    }
}
