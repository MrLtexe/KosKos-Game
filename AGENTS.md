# KosKos-Game — Unity MCP Çalışma Kuralları

Bu proje Unity (`6000.3.15f1`) üzerinde geliştirilmektedir ve `unityMCP` sunucusu üzerinden Unity Editor'e bağlıdır.

## Zorunlu Kod Değişikliği ve Derleme Akışı

`Assets/` altında herhangi bir C# scripti (`.cs`) veya Unity varlığı oluşturulduğunda, düzenlendiğinde ya da silindiğinde şu adımları **otomatik olarak** uygula:

1. **Unity'yi Yenile ve Derle:** `unityMCP` üzerinden `refresh_unity` aracını şu parametrelerle çağır:
   - `scope`: `"all"`
   - `mode`: `"force"`
   - `compile`: `"request"`
   - `wait_for_ready`: `true`
2. **Derleme ve Hazır Olma Durumunu Doğrula:** Gerekirse `mcpforunity://editor/state` kaynağını okuyarak `data.compilation.is_compiling` değerinin `false` ve `data.advice.ready_for_tools` değerinin `true` olduğundan emin ol.
3. **Console Kontrolü Yap:** `unityMCP` üzerinden `read_console` (`action: "get"`, `count: "20"`, `types: ["error", "warning", "log"]`) çağırarak derleme hatası veya yeni uyarı olup olmadığını kontrol et.
4. **Hata Varsa Düzelt ve Tekrar Doğrula:** Console'da derleme hatası görünüyorsa görevi bitirmeden önce hatayı düzeltip `refresh_unity` + `read_console` döngüsünü hatasız olana kadar tekrarla.

## Ek Kurallar

- **`.meta` dosyalarını elle oluşturma:** Yeni klasör, script veya asset eklediğinde `.meta` dosyalarının Unity tarafından `refresh_unity` ile üretilmesini sağla.
- **Çoklu Unity oturumu:** Birden fazla Unity Editor örneği bağlıysa önce `mcpforunity://instances` kaynağını oku ve `set_active_instance` ile `KosKos-Game` oturumunu sabitle.
- **Sahne / Prefab düzenlemeleri:** Sahne veya prefab değiştirmeden önce `mcpforunity://editor/state` üzerinden aktif sahneyi ve Play Mode durumunu kontrol et; Unity Editor açıkken sahne YAML dosyalarını elle bozacak müdahaleler yerine `unityMCP` araçlarını tercih et.
