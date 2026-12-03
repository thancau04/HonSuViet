using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Bảng chọn 1 trong 3 thẻ nâng cấp: hỗ trợ click chuột và phím 1 / 2 / 3.
/// </summary>
public class UpgradePanel : MonoBehaviour
{
    [Serializable]
    public class CardUI
    {
        public GameObject cardObject;
        public Button button;
        public Image iconImage;
        public TMP_Text titleText;
        public TMP_Text descText;
        public TMP_Text stackText;
        public Image accentBar;
    }

    public GameObject root;
    public CardUI[] cards = new CardUI[3];

    readonly List<UpgradeData> currentOptions = new List<UpgradeData>(3);
    Action<UpgradeData> onSelected;
    bool isShowing;

    public bool IsShowing => isShowing;

    void Awake()
    {
        if (root != null && !isShowing)
            root.SetActive(false);
    }

    void Update()
    {
        if (!isShowing || Keyboard.current == null) return;

        if (Keyboard.current.digit1Key.wasPressedThisFrame || Keyboard.current.numpad1Key.wasPressedThisFrame)
            SelectCard(0);
        else if (Keyboard.current.digit2Key.wasPressedThisFrame || Keyboard.current.numpad2Key.wasPressedThisFrame)
            SelectCard(1);
        else if (Keyboard.current.digit3Key.wasPressedThisFrame || Keyboard.current.numpad3Key.wasPressedThisFrame)
            SelectCard(2);
    }

    public void Show(List<UpgradeData> options, PlayerModifiers mods, Action<UpgradeData> callback)
    {
        currentOptions.Clear();
        if (options != null)
            currentOptions.AddRange(options);
        onSelected = callback;
        isShowing = true;

        if (root != null)
            root.SetActive(true);

        for (int i = 0; i < cards.Length; i++)
        {
            CardUI card = cards[i];
            if (card == null) continue;

            bool hasOption = i < currentOptions.Count && currentOptions[i] != null;
            if (card.cardObject != null)
                card.cardObject.SetActive(hasOption);
            else if (card.button != null)
                card.button.gameObject.SetActive(hasOption);

            if (!hasOption) continue;

            UpgradeData opt = currentOptions[i];
            int curStack = mods != null ? mods.GetStacks(opt) : 0;

            if (card.iconImage != null)
            {
                card.iconImage.sprite = opt.icon;
                card.iconImage.enabled = opt.icon != null;
            }
            if (card.titleText != null)
                card.titleText.text = opt.displayName;
            if (card.descText != null)
                card.descText.text = opt.description;
            if (card.stackText != null)
                card.stackText.text = $"Cấp {curStack + 1} / {opt.maxStacks}   [{i + 1}]";
            if (card.accentBar != null)
                card.accentBar.color = opt.accentColor;

            if (card.button != null)
            {
                int idx = i;
                card.button.onClick.RemoveAllListeners();
                card.button.onClick.AddListener(() => SelectCard(idx));
            }
        }
    }

    public void SelectCard(int index)
    {
        if (!isShowing || index < 0 || index >= currentOptions.Count) return;
        UpgradeData picked = currentOptions[index];
        Action<UpgradeData> cb = onSelected;
        AudioManager.Play("upgrade_pick");
        Transform p = LevelManager.Instance != null ? LevelManager.Instance.player : null;
        if (p == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) p = go.transform;
        }
        if (p != null)
            FxLibrary.Play("upgrade", p.position + Vector3.up * 0.5f, 1.2f);
        Hide();
        cb?.Invoke(picked);
    }

    public void Hide()
    {
        isShowing = false;
        currentOptions.Clear();
        onSelected = null;
        if (root != null)
            root.SetActive(false);
    }
}

