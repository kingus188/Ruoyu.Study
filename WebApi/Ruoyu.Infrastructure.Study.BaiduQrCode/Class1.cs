//using Newtonsoft.Json;
//using RestSharp;
//using System;

//namespace Ruoyu.Infrastructure.Study.BaiduQrCode;

//public class Class1
//{
//    private const string API_KEY = "zc98yGKu0vuERTpgPZ5wSMKp";
//    private const string SECRET_KEY = "BeeUG5mYaxOlNYzcCe7HpTvkFcAGLrAK";

//    public static void Test(string base64Img)
//    {
//        var client = new RestClient($"https://aip.baidubce.com/rest/2.0/ocr/v1/qrcode?access_token={GetAccessToken()}");
//        client.Timeout = -1;
//        var request = new RestRequest(Method.POST);
//        request.AddHeader("Content-Type", "application/x-www-form-urlencoded");
//        request.AddHeader("Accept", "application/json");
//        request.AddParameter("image", base64Img);
//        request.AddParameter("location", "true");
//        IRestResponse response = client.Execute(request);
//        Console.WriteLine(response.Content);
//    }


//    private static string GetAccessToken()
//    {
//        var client = new RestClient($"https://aip.baidubce.com/oauth/2.0/token")
//        {
//            Timeout = -1
//        };
//        var request = new RestRequest(Method.POST);
//        request.AddParameter("grant_type", "client_credentials");
//        request.AddParameter("client_id", API_KEY);
//        request.AddParameter("client_secret", SECRET_KEY);
//        var response = client.Execute(request);
//        Console.WriteLine(response.Content);
//        var result = JsonConvert.DeserializeObject<dynamic>(response.Content);
//        return result.access_token.ToString();
//    }

//    /*
//     {
//           "expires_in": 2592000,
//           "access_token": "24.204c9eda14dad71acbcfd15fc7de9440.2592000.1736239420.282335-116580852",
//       }
//     */

//    /*
//     {
//           "codes_result": [
//               {
//                   "location": {
//                       "top": 10,
//                       "left": 10,
//                       "width": 76,
//                       "height": 78
//                   },
//                   "text": [
//                       "12346"
//                   ],
//                   "type": "QR_CODE"
//               }
//           ],
//           "codes_result_num": 1,
//           "log_id": "1865678234734156875"
//       }
//     */
//}