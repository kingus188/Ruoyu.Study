using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Ruoyu.Study.Student.Domain.Services;

public class VlAnalyzerOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public string ApiBaseUrl { get; set; } = "https://api.siliconflow.cn/v1";
    public string Model { get; set; } = "Qwen/Qwen3-VL-30B-A3B-Instruct";
    public int MaxTokens { get; set; } = 1024;
    public double Temperature { get; set; } = 0.1;
    public bool Enabled { get; set; }
    public int PresignedUrlExpirySeconds { get; set; } = 3600;
    public int MaxImagesPerRequest { get; set; } = 5;
    public int RequestTimeoutSeconds { get; set; } = 60;
    public int MaxRetries { get; set; } = 2;
    public int RetryDelayMs { get; set; } = 1000;
}
