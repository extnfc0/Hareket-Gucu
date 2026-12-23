// Pose verisi üreten her kaynağın uyguladığı arayüz.
// İki uygulaması var:
//   - WebcamInputSource     → gerçek kamera + MoveNet
//   - MockPoseInputProvider → klavye ile test (kamera yokken)
// RealtimeRunnerController bu arayüze bağlanır; hangi kaynağın kullanıldığını bilmez.
public interface IPoseInputProvider
{
    // Kaynak kullanılabilir/hazır mı? (kamera açıldı ve model yüklendi mi)
    bool IsReady { get; }

    // O anki normalize pose verisini döndürür.
    PoseFrameData GetFrame();
}
