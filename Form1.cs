using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace esp32_haberlesme
{
    public partial class Form1 : Form
    {
        private TcpListener _listener;
        private bool _isListening = false;
        private StreamWriter _writer;       // ESP32'ye mesaj yazmamızı sağlayan araç
        private TcpClient _connectedClient; // Aktif olarak bağlı olan ESP32'yi tutar
        public Form1()
        {
            InitializeComponent();
        }

        // --- SUNUCUYU BAŞLATMA BUTONU ---
        private void btnStartServer_Click(object sender, EventArgs e)
        {
            if (_isListening) return;

            int port = 8080; // ESP32'nin bağlandığı port

            // IPAddress.Any: Bilayarın sahip olduğu tüm IP'lerden gelen istekleri dinle
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            _isListening = true;

            LogMessage($"Sunucu başlatıldı. {port} portu dinleniyor...");
            btnStartServer.Enabled = false;

            // Arayüzün donmaması için dinleme işlemini arka planda (async) başlatıyoruz
            _ = ListenForClientsAsync();
        }

        // --- BAĞLANTI BEKLEME (ARKA PLAN) ---
        private async Task ListenForClientsAsync()
        {
            try
            {
                while (_isListening)
                {
                    // ESP32'den gelen bağlantıyı kabul et
                    TcpClient client = await _listener.AcceptTcpClientAsync();

                    // Bağlantıyı ayrı bir task'a yolla ki aynı anda başka cihazlar da bağlanabilsin
                    _ = ProcessClientAsync(client);
                }
            }
            catch (Exception ex)
            {
                if (_isListening) LogMessage("Dinleme hatası: " + ex.Message);
            }
        }
        /*
        // --- GELEN VERİYİ OKUMA VE JSON ÇÖZÜMLEME ---
        private async Task ProcessClientAsync(TcpClient client)
        {
            _connectedClient = client; // Bağlanan ESP32'yi hafızaya al

            using (client)
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream))
            {
                // ESP32'ye mesaj göndermek için StreamWriter'ı oluştur ve AutoFlush'ı aktif et
                _writer = new StreamWriter(stream) { AutoFlush = true };

                try
                {
                    // ESP32 bağlı kaldığı SÜRECE okuma yap (Artık tek seferlik değil, sürekli dinliyoruz)
                    while (client.Connected)
                    {
                        string jsonString = await reader.ReadLineAsync();

                        if (!string.IsNullOrEmpty(jsonString))
                        {
                            // JSON'ı Parse etme işlemleri (Burası aynı kalıyor)
                            try
                            {
                                using (JsonDocument doc = JsonDocument.Parse(jsonString))
                                {
                                    JsonElement root = doc.RootElement;
                                    string mesaj = root.GetProperty("mesaj").GetString();
                                    string cihaz = root.GetProperty("cihaz").GetString();
                                    int sayac = root.GetProperty("sayac").GetInt32();

                                    LogMessage($"[{cihaz}] diyor ki: '{mesaj}' (Sayaç: {sayac})");
                                }
                            }
                            catch (JsonException ex) { MessageBox.Show(ex.Message);}
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogMessage("ESP32 Bağlantısı koptu: " + ex.Message);
                }
                finally
                {
                    _writer = null; // Bağlantı koparsa writer'ı temizle
                }
            }
        }
        */


        // --- GELEN VERİYİ OKUMA VE JSON ÇÖZÜMLEME ---
        private async Task ProcessClientAsync(TcpClient client)
        {
            _connectedClient = client; // Bağlanan ESP32'yi hafızaya al

            using (client)
            using (NetworkStream stream = client.GetStream())
            using (StreamReader reader = new StreamReader(stream))
            {
                // ESP32'ye mesaj göndermek için StreamWriter'ı oluştur ve AutoFlush'ı aktif et
                _writer = new StreamWriter(stream) { AutoFlush = true };

                try
                {
                    // ESP32 bağlı kaldığı SÜRECE okuma yap
                    while (client.Connected)
                    {
                        string jsonString = await reader.ReadLineAsync();

                        // KRİTİK DÜZELTME: Eğer ESP32 bağlantıyı koparırsa ReadLineAsync null döner.
                        // Döngüyü kırmazsak sonsuz döngüye girip formu KİLİTLER!
                        if (jsonString == null)
                        {
                            LogMessage("ESP32 ağdan koptu veya bağlantıyı kapattı.");
                            break; // Döngüyü bitir
                        }

                        if (!string.IsNullOrWhiteSpace(jsonString))
                        {
                            // JSON'ı Parse etme işlemleri
                            try
                            {
                                using (JsonDocument doc = JsonDocument.Parse(jsonString))
                                {
                                    JsonElement root = doc.RootElement;
                                    string mesaj = root.GetProperty("mesaj").GetString();
                                    string cihaz = root.GetProperty("cihaz").GetString();
                                    int sayac = root.GetProperty("sayac").GetInt32();

                                    LogMessage($"[{cihaz}] diyor ki: '{mesaj}' (Sayaç: {sayac})");
                                }
                            }
                            catch (JsonException ex)
                            {
                                LogMessage("JSON Hatası: " + ex.Message);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    LogMessage("ESP32 Bağlantı Hatası: " + ex.Message);
                }
                finally
                {
                   _writer = null; // Bağlantı koparsa writer'ı temizle
                }
            }
        }

        // --- LİSTBOX'A GÜVENLİ YAZI YAZDIRMA METODU ---
        // Farklı bir thread'den Form'a müdahale ederken çökme olmaması için Invoke kullanılır
        private void LogMessage(string text)
        {
            if (InvokeRequired)
            {
                Invoke(new Action<string>(LogMessage), text);
                return;
            }
            lstLogs.Items.Add($"{DateTime.Now:HH:mm:ss} - {text}");
            lstLogs.TopIndex = lstLogs.Items.Count - 1; // Otomatik en alta kaydır
        }

        // Form kapanırken portu serbest bırak
        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _isListening = false;
            _listener?.Stop();
        }

        private async void btnSend_click(object sender, EventArgs e)
        {
            if (_writer == null || _connectedClient == null || !_connectedClient.Connected)
            {
                MessageBox.Show($"{(_writer == null).ToString()}{(_connectedClient == null).ToString()}{(!_connectedClient.Connected).ToString()}");
                MessageBox.Show("Hata: ESP32 şu an sunucuya bağlı değil!", "Bağlantı Yok");
                return;
            }

            string mesaj = txtMessage.Text.Trim(); // TextBox'taki mesajı al

            if (!string.IsNullOrEmpty(mesaj))
            {
                try
                {
                    // Mesajı ESP32'ye gönder (WriteLineAsync otomatik olarak sonuna \n ekler)
                    await _writer.WriteLineAsync(mesaj);

                    LogMessage($"Sen (C#): {mesaj}"); // Ekrana yazdır
                    txtMessage.Clear(); // Kutuyu temizle
                }
                catch (Exception ex)
                {
                    LogMessage("Gönderme Hatası: " + ex.Message);
                }
            }
        }
       
    }
}
