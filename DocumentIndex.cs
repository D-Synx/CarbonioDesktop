using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Xml;
using Windows.Data.Pdf;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

namespace CarbonioDesktop;

internal sealed partial class MobileSession
{
    internal async Task<string> IndexPart(string id,string part,string name,CancellationToken token)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(part, @"^\d+(?:\.\d+)*$")) throw new FormatException("Partie MIME invalide.");
        string ext = Path.GetExtension(name).ToLowerInvariant();
        if (ext is not (".txt" or ".csv" or ".md" or ".docx" or ".xlsx" or ".pptx" or ".pdf" or ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tif" or ".tiff"))
            throw new FormatException("Recherche par nom disponible pour ce format.");
        const int limit = 12 * 1024 * 1024;
        var url = new Uri(server,"/service/home/~/?auth=co&id="+Uri.EscapeDataString(id)+"&part="+Uri.EscapeDataString(part));
        using var response = await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,token);
        response.EnsureSuccessStatusCode();
        if(response.Content.Headers.ContentLength>limit)throw new FormatException("Limite d’indexation de 12 Mio.");
        await response.Content.LoadIntoBufferAsync(limit,token);
        byte[] bytes=await response.Content.ReadAsByteArrayAsync(token);
        if(ext is ".txt" or ".csv" or ".md")return Encoding.UTF8.GetString(bytes,0,Math.Min(120000,bytes.Length));
        if(ext is ".docx" or ".xlsx" or ".pptx")
        {
            using var zip=new ZipArchive(new MemoryStream(bytes));
            var output=new StringBuilder();
            foreach(var entry in zip.Entries.Where(e=>e.FullName=="word/document.xml" || e.FullName=="xl/sharedStrings.xml" ||
                e.FullName.StartsWith("ppt/slides/slide",StringComparison.Ordinal) && e.FullName.EndsWith(".xml") ||
                e.FullName.StartsWith("xl/worksheets/sheet",StringComparison.Ordinal) && e.FullName.EndsWith(".xml")).Take(100))
            {
                if(entry.Length>4_000_000)continue;
                using var input=entry.Open();
                using var xml=XmlReader.Create(input,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=4_000_000});
                while(output.Length<120000 && xml.Read())if(xml.NodeType==XmlNodeType.Text)output.Append(xml.Value).Append(' ');
                if(output.Length>=120000)break;
            }
            return output.ToString();
        }
        try {
            var ocr=OcrEngine.TryCreateFromUserProfileLanguages() ?? throw new InvalidOperationException("Installez une langue OCR dans Windows.");
            using var stream=new InMemoryRandomAccessStream();
            using(var writer=new DataWriter(stream)){writer.WriteBytes(bytes);await writer.StoreAsync();writer.DetachStream();}
            stream.Seek(0);
            async Task<string> Recognize(IRandomAccessStream input){
                var decoder=await BitmapDecoder.CreateAsync(input);
                double scale=Math.Min(1,Math.Min(2400,OcrEngine.MaxImageDimension)/(double)Math.Max(decoder.PixelWidth,decoder.PixelHeight));
                using var bitmap=await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore,
                    new BitmapTransform{ScaledWidth=(uint)Math.Max(1,decoder.PixelWidth*scale),ScaledHeight=(uint)Math.Max(1,decoder.PixelHeight*scale)},
                    ExifOrientationMode.RespectExifOrientation,ColorManagementMode.DoNotColorManage);
                token.ThrowIfCancellationRequested();
                return (await ocr.RecognizeAsync(bitmap)).Text;
            }
            if(ext!=".pdf")return await Recognize(stream);
            var pdf=await PdfDocument.LoadFromStreamAsync(stream);
            var result=new StringBuilder();
            for(uint i=0;i<Math.Min(20u,pdf.PageCount) && result.Length<120000;i++){
                token.ThrowIfCancellationRequested();
                using var page=pdf.GetPage(i);
                using var rendered=new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(rendered,new PdfPageRenderOptions{DestinationWidth=1600,DestinationHeight=(uint)Math.Clamp(1600*page.Size.Height/Math.Max(1,page.Size.Width),1,2400)});
                rendered.Seek(0);result.AppendLine(await Recognize(rendered));
            }
            return result.ToString();
        }catch(Exception e) when (e is not OperationCanceledException){throw new InvalidOperationException("OCR indisponible sur ce document ou cette installation de Windows.",e);}
    }
}
