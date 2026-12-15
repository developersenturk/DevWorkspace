## Projeyi açmadan önce Git güncellik kontrolü

- Uzak Git deposuna bağlı projeler açılmadan önce otomatik Fetch yapılır. Güncelse proje doğrudan açılır.
- Geçerli dalda uzaktan gelen yeni commit'ler varsa bildirilir; Pull yapıp açabilir veya mevcut hâliyle devam edebilirsiniz.
- Yerel değişiklikler, devam eden Git işlemleri veya ayrışmış commit geçmişi varsa otomatik güncelleme engellenir ve nedeni gösterilir.
- Bağlantı hatalarında veya takip dalı ayarlanmamışsa kontrolün tamamlanamadığı belirtilir; mevcut hâliyle açma ve iptal seçenekleri sunulur.
- Kontrol, son kullanılan çözümü ve aynı depodaki proje bileşenlerini açarken de uygulanır.
