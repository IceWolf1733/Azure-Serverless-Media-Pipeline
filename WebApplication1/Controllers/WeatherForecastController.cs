using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Mvc;
using System.Text;
using Azure.Storage.Queues;

namespace WebApplication1.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CloudStorageController : ControllerBase
    {
        // 1. Buluta yeni dosya yükler
        [HttpPost("upload-log")]
        public async Task<IActionResult> UploadToCloud([FromBody] string content)
        {
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true");
            var containerClient = blobServiceClient.GetBlobContainerClient("cloud-logs");
            await containerClient.CreateIfNotExistsAsync();

            string fileName = $"log-{DateTime.UtcNow:yyyyMMdd-HHmmss}.txt";
            var blobClient = containerClient.GetBlobClient(fileName);

            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
            await blobClient.UploadAsync(stream, overwrite: true);

            return Ok(new
            {
                Message = "Dosya başarıyla Azure Blob Storage bulutuna yüklendi!",
                FileName = fileName,
                Container = "cloud-logs"
            });
        }

        // 2. Buluttaki tüm dosyaların isimlerini listeler
        [HttpGet("list-logs")]
        public async Task<IActionResult> GetAllLogs()
        {
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true");
            var containerClient = blobServiceClient.GetBlobContainerClient("cloud-logs");

            var files = new List<string>();

            await foreach (var blobItem in containerClient.GetBlobsAsync())
            {
                files.Add(blobItem.Name);
            }

            return Ok(files);
        }

        // 3. Adı verilen dosyanın içindeki yazıyı okur
        [HttpGet("read-log/{fileName}")]
        [HttpPost("upload-image")]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("Lütfen geçerli bir görsel seçin.");

            string connectionString = "UseDevelopmentStorage=true";
            var blobServiceClient = new BlobServiceClient(connectionString);
            var containerClient = blobServiceClient.GetBlobContainerClient("cloud-images");
            await containerClient.CreateIfNotExistsAsync();

            string fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName)}";
            var blobClient = containerClient.GetBlobClient(fileName);

            using var stream = file.OpenReadStream();
            await blobClient.UploadAsync(stream, new Azure.Storage.Blobs.Models.BlobHttpHeaders { ContentType = file.ContentType });

            // YENİ: Arka plan işçisine (Azure Function) kuyruktan haber ver!
            var queueOptions = new QueueClientOptions(QueueClientOptions.ServiceVersion.V2021_08_06);
            var queueClient = new QueueClient(connectionString, "image-processing-queue", queueOptions);

            await queueClient.CreateIfNotExistsAsync();
            await queueClient.SendMessageAsync(fileName);

            string imageUrl = $"{Request.Scheme}://{Request.Host}/api/CloudStorage/view-image/{fileName}";
            return Ok(new { Message = "Görsel yüklendi ve işleme kuyruğuna alındı!", ImageUrl = imageUrl });
        }


        // 2. Verilen link üzerinden görseli tarayıcıda doğrudan gösterir
        [HttpGet("view-image/{fileName}")]
        public async Task<IActionResult> ViewImage(string fileName)
        {
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true");
            var containerClient = blobServiceClient.GetBlobContainerClient("cloud-images");
            var blobClient = containerClient.GetBlobClient(fileName);

            if (!await blobClient.ExistsAsync())
                return NotFound("Görsel bulutta bulunamadı!");

            var downloadResult = await blobClient.DownloadStreamingAsync();
            return File(downloadResult.Value.Content, downloadResult.Value.Details.ContentType);
        }
        [HttpGet("read-report/{fileName}")]
        public async Task<IActionResult> ReadReport(string fileName)
        {
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true");
            var containerClient = blobServiceClient.GetBlobContainerClient("processed-reports");
            var blobClient = containerClient.GetBlobClient($"{fileName}-rapor.txt");

            if (!await blobClient.ExistsAsync())
                return NotFound("Rapor henüz oluşturulmamış!");

            var downloadResult = await blobClient.DownloadContentAsync();
            return Ok(downloadResult.Value.Content.ToString());
        }

        public async Task<IActionResult> ReadLog(string fileName)
        {
            var blobServiceClient = new BlobServiceClient("UseDevelopmentStorage=true");
            var containerClient = blobServiceClient.GetBlobContainerClient("cloud-logs");
            var blobClient = containerClient.GetBlobClient(fileName);

            if (!await blobClient.ExistsAsync())
                return NotFound("Dosya bulutta bulunamadı!");

            var downloadResult = await blobClient.DownloadContentAsync();
            string textContent = downloadResult.Value.Content.ToString();

            return Ok(new { FileName = fileName, Content = textContent });
        }
    }
}
