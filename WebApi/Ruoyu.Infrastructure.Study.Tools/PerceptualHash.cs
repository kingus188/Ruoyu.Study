using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;

namespace Ruoyu.Infrastructure.Study.Tools;

public class PerceptualHash
{
    public static bool Match(string hash1, string hash2, int distance = 10)
    {
        if (string.IsNullOrWhiteSpace(hash1)) { return false; }
        if (string.IsNullOrWhiteSpace(hash2)) { return false; }

        return GetHammingDistance(hash1, hash2) < distance;
    }

    // 计算汉明距离方法
    private static int GetHammingDistance(string hash1, string hash2)
    {
        if (hash1.Length != hash2.Length)
        {
            throw new ArgumentException("Hash length not match");
        }

        var distance = 0;
        for (var i = 0; i < hash1.Length; i++)
        {
            if (hash1[i] != hash2[i])
            {
                distance++;
            }
        }
        return distance;
    }

    // 计算感知哈希的方法
    public static string Calculate(byte[] imageBytes)
    {
        using var ms = new MemoryStream(imageBytes);
        using var image = Image.Load<Rgba32>(ms);
        // 调整图像尺寸，通常先转换为灰度图，这里采用常用的尺寸32x32
        image.Mutate(x => x.Resize(32, 32).Grayscale());

        // 获取像素数据二维数组表示
        var pixels = GetPixels(image);

        // 应用离散余弦变换（DCT）
        var dctMatrix = ApplyDCT(pixels);

        // 提取左上角8x8区域（通常选取低频部分来代表图像感知特征）
        var reducedDctMatrix = ExtractLowFrequencyRegion(dctMatrix);

        // 计算平均哈希值（这里的平均是针对提取的低频部分）
        var avg = CalculateAverage(reducedDctMatrix);

        // 根据与平均值比较生成感知哈希字符串
        var hash = GenerateHashFromMatrix(reducedDctMatrix, avg);

        return hash;
    }

    // 获取图像像素数据并转为二维数组
    private static int[,] GetPixels(Image<Rgba32> image)
    {
        var pixels = new int[image.Width, image.Height];
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                var color = image[x, y];
                pixels[x, y] = color.R;
            }
        }
        return pixels;
    }

    // 应用离散余弦变换（DCT）
    private static double[,] ApplyDCT(int[,] pixels)
    {
        var width = pixels.GetLength(0);
        var height = pixels.GetLength(1);
        var dctMatrix = new double[width, height];

        for (var u = 0; u < width; u++)
        {
            var alphaX = (u == 0) ? Math.Sqrt(1.0 / width) : Math.Sqrt(2.0 / width);
            for (var v = 0; v < height; v++)
            {
                var alphaY = (v == 0) ? Math.Sqrt(1.0 / height) : Math.Sqrt(2.0 / height);
                double sum = 0;
                for (var x = 0; x < width; x++)
                {
                    for (var y = 0; y < height; y++)
                    {
                        sum += pixels[x, y] * Math.Cos(((2 * x + 1) * u * Math.PI) / (2 * width)) *
                               Math.Cos(((2 * y + 1) * v * Math.PI) / (2 * height));
                    }
                }
                dctMatrix[u, v] = alphaX * alphaY * sum;
            }
        }
        return dctMatrix;
    }

    // 提取低频区域（例如左上角8x8区域）
    private static double[,] ExtractLowFrequencyRegion(double[,] dctMatrix)
    {
        const int startX = 0;
        const int startY = 0;
        const int size = 8;
        var reducedMatrix = new double[size, size];
        for (var x = startX; x < startX + size; x++)
        {
            for (var y = startY; y < startY + size; y++)
            {
                reducedMatrix[x - startX, y - startY] = dctMatrix[x, y];
            }
        }
        return reducedMatrix;
    }

    // 计算平均值
    private static double CalculateAverage(double[,] matrix)
    {
        var count = matrix.GetLength(0) * matrix.GetLength(1);
        double sum = 0;
        for (var x = 0; x < matrix.GetLength(0); x++)
        {
            for (var y = 0; y < matrix.GetLength(1); y++)
            {
                sum += matrix[x, y];
            }
        }
        return sum / count;
    }

    // 根据与平均值比较生成哈希字符串
    private static string GenerateHashFromMatrix(double[,] matrix, double avg)
    {
        var hash = "";
        for (var x = 0; x < matrix.GetLength(0); x++)
        {
            for (var y = 0; y < matrix.GetLength(1); y++)
            {
                hash += (matrix[x, y] > avg) ? "1" : "0";
            }
        }
        return hash;
    }
}