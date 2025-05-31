using Microsoft.VisualStudio.TestTools.UnitTesting;
using Ruoyu.Infrastructure.Study.Tools;

namespace TestProject1;

[TestClass]
public class UnitTest1
{
    [TestMethod]
    public void TestMethod1()
    {
        var qrBytes = QrCode.Generate("12346");
        var qrStr = ImageTool.ToBase64(qrBytes);
        var value = QrCode.ScanFirstQrCode(qrBytes);

        var codeBytes = ImageTool.StringToImage("241203033808861"); 
        var codeStr = ImageTool.ToBase64(codeBytes);

        var dir = Directory.GetCurrentDirectory();
        var path = Path.Combine(dir, "31.jpg");
        var imageBytes = File.ReadAllBytes(path);

        var combine = ImageTool.CombineImagesToA4Proportional(qrBytes, codeBytes, imageBytes);
        var basr64 = ImageTool.ToBase64(combine);
    }
}