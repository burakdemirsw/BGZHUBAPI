# LLM Planner Teknik Not

## Yeni Konfigürasyon Anahtarları
`Presentation/Api/appsettings*.json` içinde `LlmPlanner` bölümü eklendi:

- `LlmPlanner:Provider`: `OpenAi` veya `SqlCoder`
- `LlmPlanner:EnableFallbackToOpenAi`: `true` ise SQLCoder plan üretimi başarısız olduğunda OpenAI fallback devreye girer
- `LlmPlanner:OpenAi:Model`: OpenAI planner model etiketi (log/telemetry)
- `LlmPlanner:SqlCoder:Endpoint`: SQLCoder planner endpoint
- `LlmPlanner:SqlCoder:Model`: SQLCoder model adı
- `LlmPlanner:SqlCoder:TimeoutSeconds`: SQLCoder HTTP timeout

## Provider Seçimi
- Varsayılan davranış korunur: `Provider = OpenAi`.
- `Provider = SqlCoder` yapıldığında Nebim custom query plan üretimi SQLCoder üzerinden çalışır.

## Fallback Davranışı
- Sadece SQLCoder aktifken ve `EnableFallbackToOpenAi = true` ise fallback uygulanır.
- SQLCoder başarısız olursa OpenAI ile ikinci deneme yapılır.
- Log kayıtlarında provider/model/fallback bilgileri `Model` ve `Endpoint` alanlarına yansıtılır.

## SQLCoder Prompt Stratejisi
- SQLCoder çağrısında tek parça planner prompt gönderilir: görev tanımı + çıktı şeması + izinli şema + kullanıcı isteği.
- En kritik kural prompt içinde korunur: "Sadece JSON döndür, SQL/açıklama yazma."
- İlk yanıt parse edilemezse aynı istek bir kez daha retry edilir ve ek talimat gönderilir: "Önceki çıktı geçersizdi. Sadece geçerli JSON döndür."
