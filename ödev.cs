using System;
using System.IO;
using System.Threading;
using System.Timers;

namespace BSM316_Odev3_Simulation
{
    public class STM32_Simulation
    {
        // Ödev İsterleri Değişkenleri
        private byte blink_count = 4;        // d şıkkı: 4-7 arası değer alacak
        private int timer_seconds = 0;       // a şıkkı: 1 saniyede bir artacak sayaç
        private int cycle_seconds = 0;       // c şıkkı: Döngü içi saniye takibi
        private int toggle_counter = 0;      // b şıkkı: LED konum değiştirme sayısı
        private int led_state = 0;           // 0: Blink dönemi, 1: 5sn Bekleme dönemi
        
        // Simüle Edilen Donanım Durumları
        private bool PC13_LED = false;       // b şıkkı: LED Durumu (True: Yanıyor, False: Sönük)
        private bool PA1_Output = false;     // h şıkkı: Sabit Lojik 0 Çıkışı

        // Flash Hafıza Simülasyonu Dosya Yolu (e & f şıkları)
        private readonly string flashFilePath = "mcu_flash_page63.bin";

        // Donanımsal Zamanlayıcı (a şıkkı: TIM2 yerine System.Timers.Timer)
        private System.Timers.Timer TIM2_Timer;

        // Buton Zaman Takibi (g şıkkı)
        private DateTime buttonPressStartTime;
        private bool isButtonCurrentlyPressed = false;

        public STM32_Simulation()
        {
            // h şıkkı: PA1 pini lojik 0 olarak yapılandırılsın ve program boyunca değişmesin
            PA1_Output = false; 
            
            // e & f şıkları: Flash Bellek Kontrolü ve Yükleme
            InitFlashMemory();

            // a şıkkı: TIM2 Zamanlayıcısını saniyede 1 kere tetiklenecek şekilde konfigüre et (1000 ms)
            TIM2_Timer = new System.Timers.Timer(1000);
            TIM2_Timer.Elapsed += TIM2_PeriodElapsedCallback;
            TIM2_Timer.AutoReset = true;
        }

        public void StartSystem()
        {
            TIM2_Timer.Start();
            Console.WriteLine($"[SİSTEM] STM32 Çalışmaya Başladı. Mevcut Blink Sayısı: {blink_count}");
            Console.WriteLine($"[PA1 ÇIKIŞI] Lojik Durum: {(PA1_Output ? "1" : "0")}"); // h şıkkı doğrulaması
        }

        public void StopSystem()
        {
            TIM2_Timer.Stop();
        }

        #region a & b & c Şıkları: TIM2 Kesme Yönetimi
        // a ve b şıkları: TIM2 Interrupt Handler Simülasyonu
        private void TIM2_PeriodElapsedCallback(object sender, ElapsedEventArgs e)
        {
            timer_seconds++;
            cycle_seconds++;

            if (led_state == 0) // Blink Aşaması
            {
                PC13_LED = !PC13_LED; // b şıkkı: LED'i saniyede 1 kere yakıp söndür
                toggle_counter++;

                Console.WriteLine($"[Zaman: {timer_seconds}sn] LED Konumu Değişti -> {(PC13_LED ? "YANIYOR (O)" : "SÖNÜK (X)")}");

                // c şıkkı: blink_count kadar 1'er saniye yanıp söndükten sonra
                if (toggle_counter >= (blink_count * 2))
                {
                    PC13_LED = false; // LED'i söndür
                    led_state = 1;    // 5 saniyelik sönük bekleme aşamasına geç
                    cycle_seconds = 0;
                    Console.WriteLine($"[DÖNGÜ] LED {blink_count} kez yanıp söndü. 5 saniyelik sönük durma aşamasına geçiliyor...");
                }
            }
            else if (led_state == 1) // c şıkkı: 5sn. sönük dursun aşaması
            {
                PC13_LED = false; // Sönük kalmasını garanti et

                if (cycle_seconds >= 5)
                {
                    led_state = 0; // Çalışma düzenini başa sar (Sürekli tekrarlansın)
                    toggle_counter = 0;
                    cycle_seconds = 0;
                    Console.WriteLine("[DÖNGÜ] 5 saniye doldu. Tekrar yanıp sönme serisi başlıyor.");
                }
            }
        }
        #endregion

        #region d & g Şıkları: Buton Algoritması (Masaüstünden Çağrılacak Fonksiyonlar)
        // Butona basıldığında tetiklenecek fonksiyon (A0 ve A1 kısa devre anı)
        public void ButtonPressed()
        {
            if (!isButtonCurrentlyPressed)
            {
                isButtonCurrentlyPressed = true;
                buttonPressStartTime = DateTime.Now;
                Console.WriteLine("\n[BUTON] Butona basıldı (A0 - A1 pinleri kısa devre edildi)...");
            }
        }

        // Buton bırakıldığında tetiklenecek fonksiyon
        public void ButtonReleased()
        {
            if (isButtonCurrentlyPressed)
            {
                isButtonCurrentlyPressed = false;
                TimeSpan pressDuration = DateTime.Now - buttonPressStartTime;
                double totalSeconds = pressDuration.TotalSeconds;

                Console.WriteLine($"[BUTON] Buton bırakıldı. Basılı kalma süresi: {totalSeconds:F2} saniye.");

                // g şıkkı: En az 3 saniye boyunca buton basılı tutulursa fabrika ayarlarına dönsün
                if (totalSeconds >= 3.0)
                {
                    blink_count = 4;
                    WriteToFlash(blink_count);
                    Console.WriteLine($"[FABRİKA AYARI] Sistem fabrika ayarlarına döndü! Blink sayısı: {blink_count} (Flash'a yazıldı).");
                }
                // d şıkkı: Kısa basıldıysa artırma mantığı
                else if (totalSeconds > 0.05) // 50ms debounce filtresi
                {
                    if (blink_count < 7)
                    {
                        blink_count++;
                    }
                    else if (blink_count == 7)
                    {
                        blink_count = 4;
                    }

                    // e şıkkı: blink_count değeri her değiştiğinde değer MCU flash'ına yazılsın
                    WriteToFlash(blink_count);
                    Console.WriteLine($"[GÜNCELLEME] Blink sayısı değiştirildi. Yeni Değer: {blink_count} (Flash'a yazıldı).");
                }
            }
        }
        #endregion

        #region e & f Şıkları: Flash Bellek (EEPROM Emülasyonu) Yönetimi
        private void InitFlashMemory()
        {
            // f şıkkı: Dahili flash memory alanı daha önce yazılmamışsa tüm byte'lar 0xFFFF'tir (Simülasyonda dosya yoksa)
            if (!File.Exists(flashFilePath))
            {
                Console.WriteLine("[FLASH] Hafıza alanı boş (0xFFFF tespit edildi).");
                blink_count = 4; // f şıkkı: elde ettiğiniz değer 7'den büyükse (veya boşsa) değeri 4 yapın
                WriteToFlash(blink_count);
            }
            else
            {
                // e şıkkı: Yazılım çalışmaya başladığında blink_count değeri MCU flash'ından yüklensin
                blink_count = ReadFromFlash();
                
                // Güvenlik kontrolü (Hafıza bozulmalarına karşı f şıkkı isterinin validasyonu)
                if (blink_count < 4 || blink_count > 7)
                {
                    blink_count = 4;
                    WriteToFlash(blink_count);
                }
                Console.WriteLine($"[FLASH] Değer hafızadan başarıyla yüklendi. Okunan Değer: {blink_count}");
            }
        }

        private void WriteToFlash(byte value)
        {
            try
            {
                File.WriteAllBytes(flashFilePath, new byte[] { value });
            }
            catch (Exception ex)
            {
                Console.WriteLine("[HATA] Flash belleğe yazılamadı: " + ex.Message);
            }
        }

        private byte ReadFromFlash()
        {
            try
            {
                byte[] data = File.ReadAllBytes(flashFilePath);
                return data.Length > 0 ? data[0] : (byte)4;
            }
            catch
            {
                return 4;
            }
        }
        #endregion
    }

    // Konsol üzerinden test etmek için örnek Program Giriş Noktası (Main)
    class Program
    {
        static void Main(string[] args)
        {
            STM32_Simulation mcu = new STM32_Simulation();
            mcu.StartSystem();

            Console.WriteLine("\n--- TEST PANELİ ---");
            Console.WriteLine("Kısa basma simülasyonu için 'B' tuşuna basıp hemen ardından 'Enter' yapın.");
            Console.WriteLine("Uzun basma (3sn+) simülasyonu için 'L' tuşuna basıp hemen ardından 'Enter' yapın.");
            Console.WriteLine("Çıkış için 'X' yazın.\n");

            while (true)
            {
                string input = Console.ReadLine()?.ToUpper();

                if (input == "B")
                {
                    mcu.ButtonPressed();
                    Thread.Sleep(200); // 200 ms kısa basma simülasyonu
                    mcu.ButtonReleased();
                }
                else if (input == "L")
                {
                    mcu.ButtonPressed();
                    Console.WriteLine("[SİMÜLASYON] 3.5 saniye bekleniyor...");
                    Thread.Sleep(3500); // 3.5 saniye uzun basma simülasyonu
                    mcu.ButtonReleased();
                }
                else if (input == "X")
                {
                    mcu.StopSystem();
                    break;
                }
            }
        }
    }
}