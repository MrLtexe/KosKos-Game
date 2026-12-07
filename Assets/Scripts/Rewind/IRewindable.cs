using System.Collections.Generic;
using UnityEngine;

// Geri sarma sistemine (RewindManager) kayıt olabilen bileşenlerin ortak arayüzü.
// Tüm takipçiler RewindManager tarafından yönetilen ortak zaman çizelgesiyle senkronize çalışır.
public interface IRewindable
{
    void OnStartRecording();
    void RecordSnapshot();
    void CompactHalf();
    void OnBeginRewind();
    void EvaluateRewind(int indexA, int indexB, float alpha, float progress01);
    void OnEndRewind(bool completed);
}

// Sadece belirli anlarda durumu değişen nesneler (kırılma, toplanabilir, batarya, düşman ölümü vb.)
// için olay bazlı geri sarma arayüzü. Her kare kayıt yerine sadece olay anı kaydedilir.
public interface IRewindEventTarget
{
    void OnRewindUndoEvent(int eventCode);
}

// Geri sarma tamponları için sıfır bellek tahsisli (zero-GC) ortak yardımcılar.
public static class RewindUtils
{
    // Checkpoint başlangıcını (0) ve en son kareyi (count - 1) koruyarak ara kareleri yarıya indirir.
    public static void CompactHalf<T>(List<T> list)
    {
        int count = list.Count;
        if (count <= 3) return;

        int write = 1;
        for (int read = 2; read < count - 1; read += 2)
        {
            list[write++] = list[read];
        }
        list[write++] = list[count - 1];
        list.RemoveRange(write, count - write);
    }
}
