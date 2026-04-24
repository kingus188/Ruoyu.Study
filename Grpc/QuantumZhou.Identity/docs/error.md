\[2026-04-24 13:58:18.130] \[INFO] Logger initialized with 2 paths: C:\Users\Phil\Desktop\win-x86\logs\admin-tool-20260424.log, C:\Users\Phil\AppData\Local\AdminTool\logs\admin-tool-20260424.log
\[2026-04-24 13:58:18.135] \[INFO] LoginForm initialized
\[2026-04-24 13:58:18.216] \[INFO] Static constructor: Http2UnencryptedSupport=True
\[2026-04-24 13:58:18.218] \[INFO] Configuration loaded: Server=<http://192.168.56.5:5001>, AppId=ee5501903c334614a2860b442edfc619
\[2026-04-24 13:58:19.278] \[INFO] Attempting to connect: Address=<http://192.168.56.5:5001>, AppId=ee5501903c334614a2860b442edfc619
\[2026-04-24 13:58:19.296] \[INFO] Connecting to <http://192.168.56.5:5001>, Http2UnencryptedSupport=True
\[2026-04-24 13:58:19.297] \[INFO] gRPC channel disposed
\[2026-04-24 13:58:19.331] \[INFO] gRPC channel created for <http://192.168.56.5:5001>
\[2026-04-24 13:58:19.336] \[INFO] Testing connection with AppId=ee5501903c334614a2860b442edfc619, ServerAddress=<http://192.168.56.5:5001>
\[2026-04-24 13:58:19.337] \[INFO] Calling GetUserByUsernameAsync...
\[2026-04-24 13:58:19.525] \[ERROR] gRPC error during connection test: StatusCode=Internal, Detail=Error starting gRPC call. HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError) HttpProtocolException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError), Status=Status(StatusCode="Internal", Detail="Error starting gRPC call. HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError) HttpProtocolException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError)", DebugException="System.Net.Http.HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError)"), DebugException=System.Net.Http.HttpRequestException:The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError)
InnerException: System.Net.Http.HttpRequestException:The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError)
StackTrace: at AdminTool.Services.IdentityGrpcClient.TestConnectionAsync() in D:\Code\Ruoyu.Study\Grpc\QuantumZhou.Identity\tools\AdminTool\Services\IdentityGrpcClient.cs:line 100
\[2026-04-24 13:58:19.526] \[WARN] Connection failed: gRPC 错误: Status=Internal, Detail=Error starting gRPC call. HttpRequestException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError) HttpProtocolException: The HTTP/2 server closed the connection. HTTP/2 error code 'HTTP\_1\_1\_REQUIRED' (0xd). (HttpProtocolError)
\[2026-04-24 13:58:20.998] \[INFO] gRPC channel disposed
\[2026-04-24 13:58:20.999] \[INFO] IdentityGrpcClient disposed
\[2026-04-24 13:58:20.999] \[INFO] LoginForm closing
