using Azure.Storage.Blobs;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Storage.Blobs;
using Microsoft.Azure.WebJobs;
using Microsoft.Extensions.Logging;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;
using System;
using System.IO;
using System.Threading.Tasks;

namespace ImageCompressionUsingBlobTrigger
{
    public class ImageModificationBlobTrigger
    {
        private readonly string _connectionString;

        public ImageModificationBlobTrigger()
        {
            _connectionString = Environment.GetEnvironmentVariable("AzureWebJobsStorage");
        }

        [Function("ImageBlobTrigger")]
        public async Task Run(
            [Microsoft.Azure.Functions.Worker.BlobTrigger("images/{name}", Connection = "AzureWebJobsStorage")] Stream imageStream,
            string name,
            FunctionContext context)
        {
            var logger = context.GetLogger("ImageBlobTrigger");

            logger.LogInformation($"Blob trigger fired for file: {name}");
            logger.LogInformation($"Original Size: {imageStream.Length} bytes");

            try
            {
                using Image image = await Image.LoadAsync(imageStream);

                image.Mutate(x => x.Resize(new ResizeOptions
                {
                    Mode = ResizeMode.Max,
                    Size = new Size(800, 800)
                }));

                using MemoryStream compressedStream = new MemoryStream();

                var jpegEncoder = new JpegEncoder
                {
                    Quality = 60
                };

                await image.SaveAsync(compressedStream, jpegEncoder);
                compressedStream.Position = 0;

                string compressedFileName = Path.ChangeExtension(name, ".jpg");

                BlobContainerClient containerClient =
                    new BlobContainerClient(_connectionString, "compressed-images");

                await containerClient.CreateIfNotExistsAsync();

                BlobClient blobClient =
                    containerClient.GetBlobClient(compressedFileName);

                await blobClient.UploadAsync(compressedStream, overwrite: true);

                logger.LogInformation($"Compressed image saved as: {compressedFileName}");
            }
            catch (Exception ex)
            {
                logger.LogError($"Error processing image: {ex.Message}");
                throw;
            }
        }
    }
}
