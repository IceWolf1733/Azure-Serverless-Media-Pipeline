using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Azure.Storage.Blobs;
using Azure.Storage.Queues.Models;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace ImageProcessorFunction;

public class Function1
{
    private readonly ILogger<Function1> _logger;

    public Function1(ILogger<Function1> logger)
    {
        _logger = logger;
    }

    [Function(nameof(Function1))]
    public async Task Run([QueueTrigger("image-processing-queue", Connection = "")] string fileName)
    {
        try
        {
            _logger.LogInformation($"[SUNUCUSUZ İŞÇİ UYANDI] Yeni fotoğraf yakalandı: {fileName}");

            var blobOptions = new BlobClientOptions(BlobClientOptions.ServiceVersion.V2021_08_06);
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true", blobOptions);

            var imagesContainer = blobServiceClient.GetBlobContainerClient("cloud-images");
            var imageBlob = imagesContainer.GetBlobClient(fileName);
            var properties = await imageBlob.GetPropertiesAsync();
            long fileSizeKB = properties.Value.ContentLength / 1024;

            var reportsContainer = blobServiceClient.GetBlobContainerClient("processed-reports");
            await reportsContainer.CreateIfNotExistsAsync();

            string reportContent = $"Dosya Adi: {fileName}\nBoyut: {fileSizeKB} KB\nDurum: Basariyla Islendi\nIslem Zamani (UTC): {DateTime.UtcNow}";
            var reportBlob = reportsContainer.GetBlobClient($"{fileName}-rapor.txt");

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(reportContent));
            await reportBlob.UploadAsync(stream, overwrite: true);

            _logger.LogInformation($"[İŞLEM TAMAM] {fileName} analiz edildi ve buluta raporu yazıldı!");
        }
        catch (Exception ex)
        {
            _logger.LogError($"[HATA YAKALANDI]: {ex.Message}");
        }
    }

}
