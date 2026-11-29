using System.Collections.Generic;
using UnityEngine;

// Bölüm içi diyalog: oyuncu bu alana girince diyalog başlar (oyun diyalog boyunca durur, DialogueSystem ayarı).
// Bölüm başına bir kez oynar; ölüp tekrar geçince yeniden oynamaz.
// Diyalog bölüm sonundaki (LevelGoal) gibi seçilir: DialogueData ya da doğrudan satırlar.
[RequireComponent(typeof(Collider))]
public class DialogueTrigger : MonoBehaviour
{
    [Header("Diyalog")]
    [Tooltip("Oyuncu bu alana girince oynatılacak diyalog verisi.")]
    [SerializeField] private DialogueData dialogueData;

    [Tooltip("DialogueData yerine doğrudan buradan diyalog satırları girmek isterseniz kullanabilirsiniz (DialogueData boşsa kullanılır).")]
    [SerializeField] private List<DialogueLine> dialogueLines = new List<DialogueLine>();

    private bool triggered;

    private void OnTriggerEnter(Collider other)
    {
        if (triggered) return;
        Rigidbody body = other.attachedRigidbody;
        if (body == null || !body.TryGetComponent(out PlayerDeath death) || death.IsDead) return;

        bool hasData = dialogueData != null && dialogueData.Lines != null && dialogueData.Lines.Count > 0;
        bool hasLines = dialogueLines != null && dialogueLines.Count > 0;
        if (!hasData && !hasLines)
        {
            Debug.LogWarning("[DialogueTrigger] Diyalog atanmamış: 'dialogueData' veya 'dialogueLines' doldurun.", this);
            return;
        }
        if (DialogueSystem.Instance == null)
        {
            Debug.LogWarning("[DialogueTrigger] Sahnede DialogueSystem yok.", this);
            return;
        }

        triggered = true;
        if (hasData) DialogueSystem.Instance.StartDialogue(dialogueData);
        else DialogueSystem.Instance.StartDialogue(dialogueLines);
    }
}
