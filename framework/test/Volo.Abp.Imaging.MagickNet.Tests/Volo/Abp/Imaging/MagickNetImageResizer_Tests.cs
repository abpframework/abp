using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ImageMagick;
using Shouldly;
using Volo.Abp.DependencyInjection;
using Xunit;

namespace Volo.Abp.Imaging;

public class MagickNetImageResizer_Tests : AbpImagingMagickNetTestBase
{
    public IImageResizer ImageResizer { get; }
    
    public MagickNetImageResizer_Tests()
    {
        ImageResizer = GetRequiredService<IImageResizer>();
    }
    
    [Fact]
    public async Task Should_Resize_Jpg()
    {
        await using var jpegImage = ImageFileHelper.GetJpgTestFileStream();
        var resizedImage = await ImageResizer.ResizeAsync(jpegImage, new ImageResizeArgs(100, 100));

        resizedImage.ShouldNotBeNull();
        resizedImage.State.ShouldBe(ImageProcessState.Done);
        resizedImage.Result.Length.ShouldBeLessThan(jpegImage.Length);
        
        resizedImage.Result.Dispose();
    }

    [Fact]
    public async Task Should_Resize_Png()
    {
        await using var pngImage = ImageFileHelper.GetPngTestFileStream();
        var resizedImage = await ImageResizer.ResizeAsync(pngImage, new ImageResizeArgs(100, 100));

        resizedImage.ShouldNotBeNull();
        resizedImage.State.ShouldBe(ImageProcessState.Done);
        resizedImage.Result.Length.ShouldBeLessThan(pngImage.Length);
        
        resizedImage.Result.Dispose();
    }

    [Fact]
    public async Task Should_Resize_Webp()
    {
        await using var webpImage = ImageFileHelper.GetWebpTestFileStream();
        var resizedImage = await ImageResizer.ResizeAsync(webpImage, new ImageResizeArgs(100, 100));

        resizedImage.ShouldNotBeNull();
        resizedImage.State.ShouldBe(ImageProcessState.Done);
        resizedImage.Result.Length.ShouldBeLessThan(webpImage.Length);
        
        resizedImage.Result.Dispose();
    }
    
    [Fact]
    public async Task Should_Resize_Stream_And_Byte_Array_The_Same()
    {
        await using var jpegImage = ImageFileHelper.GetJpgTestFileStream();
        var jpegBytes = await jpegImage.GetAllBytesAsync();
        var resizedImage1 = await ImageResizer.ResizeAsync(new MemoryStream(jpegBytes), new ImageResizeArgs(100, 100));
        var resizedImage2 = await ImageResizer.ResizeAsync(jpegBytes, new ImageResizeArgs(100, 100));

        resizedImage1.ShouldNotBeNull();
        resizedImage1.State.ShouldBe(ImageProcessState.Done);
        resizedImage1.Result.Length.ShouldBeLessThan(jpegBytes.Length);
        resizedImage1.Result.Position.ShouldBe(0);

        resizedImage2.ShouldNotBeNull();
        resizedImage2.State.ShouldBe(ImageProcessState.Done);
        resizedImage2.Result.LongLength.ShouldBeLessThan(jpegBytes.Length);

        (await resizedImage1.Result.GetAllBytesAsync()).ShouldBe(resizedImage2.Result);

        resizedImage1.Result.Dispose();
    }

    [Fact]
    public async Task Should_Throw_When_Cancelled_Before_Writing_Stream()
    {
        using var cancellationTokenSource = new CancellationTokenSource();
        var contributor = new CancellingMagickImageResizerContributor(cancellationTokenSource);
        await using var jpegImage = ImageFileHelper.GetJpgTestFileStream();

        await Should.ThrowAsync<OperationCanceledException>(async () =>
        {
            await contributor.TryResizeAsync(jpegImage, new ImageResizeArgs(100, 100, ImageResizeMode.Stretch), cancellationToken: cancellationTokenSource.Token);
        });
    }

    [DisableConventionalRegistration]
    private class CancellingMagickImageResizerContributor : MagickImageResizerContributor
    {
        private readonly CancellationTokenSource _cancellationTokenSource;

        public CancellingMagickImageResizerContributor(CancellationTokenSource cancellationTokenSource)
        {
            _cancellationTokenSource = cancellationTokenSource;
        }

        protected override void Resize(MagickImage image, ImageResizeArgs resizeArgs)
        {
            base.Resize(image, resizeArgs);
            _cancellationTokenSource.Cancel();
        }
    }
}