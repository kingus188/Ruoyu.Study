using Ruoyu.Infrastructure.Study.Tools;

namespace TestProject1;

[TestClass]
public class UnitTest1
{
    [TestMethod]
    public void TestMethod1()
    {
        var bytes = QrCode.Generate("12346");
        var str = ImageTool.ToBase64(bytes);

        bytes = ImageTool.ToImageBytes("241203033808861"); 
        str = ImageTool.ToBase64(bytes);
    }
}