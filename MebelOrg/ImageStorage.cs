using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MebelOrg;

/// <summary>
/// Работа с изображениями товаров. В базе данных хранятся только имена файлов,
/// сами файлы лежат в папке Images рядом с исполняемым файлом приложения.
/// </summary>
public static class ImageStorage
{
    /// <summary>Файл-заглушка для товаров без фотографии.</summary>
    public const string Placeholder = "picture.png";

    /// <summary>Папка с изображениями рядом с исполняемым файлом.</summary>
    public static string ImagesDirectory => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Images");

    /// <summary>Возвращает полный путь к изображению; если файла нет — путь к заглушке.</summary>
    public static string ResolvePath(string relativePath)
    {
        string fileName = string.IsNullOrWhiteSpace(relativePath)
            ? Placeholder
            : Path.GetFileName(relativePath.Trim());

        string fullPath = Path.Combine(ImagesDirectory, fileName);
        if (File.Exists(fullPath))
        {
            return fullPath;
        }

        string placeholderPath = Path.Combine(ImagesDirectory, Placeholder);
        return File.Exists(placeholderPath) ? placeholderPath : null;
    }

    /// <summary>
    /// Загружает изображение без блокировки файла на диске:
    /// поток читается целиком (BitmapCacheOption.OnLoad) и закрывается, изображение замораживается.
    /// </summary>
    public static ImageSource LoadImage(string relativePath)
    {
        string fullPath = ResolvePath(relativePath);
        if (fullPath == null)
        {
            return null;
        }

        try
        {
            BitmapImage image = new BitmapImage();
            using (FileStream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
            }

            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Максимальные размеры фотографии товара, пикселей.
    /// Изображение большего размера при сохранении уменьшается пропорционально.
    /// </summary>
    public const int MaxWidth = 300;
    public const int MaxHeight = 200;

    /// <summary>Загружает изображение товара для превью, не блокируя файл.</summary>
    public static ImageSource GetImageWithoutCaching(string relativePath)
    {
        return LoadImage(relativePath);
    }

    /// <summary>Загружает произвольный файл изображения (например, только что выбранный пользователем).</summary>
    public static ImageSource GetImageFromFile(string fullPath)
    {
        try
        {
            BitmapImage image = new BitmapImage();
            using (FileStream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = stream;
                image.EndInit();
            }

            image.Freeze();
            return image;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Копирует выбранный пользователем файл в папку Images приложения.
    /// Если изображение больше 300×200 пикселей, оно уменьшается пропорционально и сохраняется в PNG.
    /// Возвращает имя сохранённого файла либо null, если сохранить не удалось.
    /// </summary>
    public static string SaveImage(FileInfo source, out string error)
    {
        error = null;

        if (source == null || !source.Exists)
        {
            error = "Файл изображения не найден.";
            return null;
        }

        try
        {
            Directory.CreateDirectory(ImagesDirectory);

            BitmapImage image = (BitmapImage)GetImageFromFile(source.FullName);
            if (image == null)
            {
                error = "Не удалось прочитать файл изображения.";
                return null;
            }

            double scale = Math.Min(1.0, Math.Min((double)MaxWidth / image.PixelWidth, (double)MaxHeight / image.PixelHeight));
            string extension = scale < 1.0 ? ".png" : source.Extension.ToLowerInvariant();
            string fileName = MakeUniqueName(Path.GetFileNameWithoutExtension(source.Name), extension);
            string targetPath = Path.Combine(ImagesDirectory, fileName);

            if (scale < 1.0)
            {
                TransformedBitmap resized = new TransformedBitmap(image, new ScaleTransform(scale, scale));
                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(resized));

                using (FileStream output = new FileStream(targetPath, FileMode.CreateNew, FileAccess.Write))
                {
                    encoder.Save(output);
                }
            }
            else
            {
                File.Copy(source.FullName, targetPath);
            }

            return fileName;
        }
        catch (UnauthorizedAccessException)
        {
            error = "Нет прав на запись в папку Images.";
            return null;
        }
        catch (IOException exception)
        {
            error = exception.Message;
            return null;
        }
    }

    /// <summary>Удаляет файл изображения из папки Images. Файл-заглушка не удаляется.</summary>
    public static bool DeleteImage(string relativePath, out string error)
    {
        error = null;

        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return true;
        }

        string fileName = Path.GetFileName(relativePath.Trim());
        if (string.Equals(fileName, Placeholder, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        try
        {
            string fullPath = Path.Combine(ImagesDirectory, fileName);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }

            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    /// <summary>Подбирает свободное имя файла: при совпадении добавляет суффикс _1, _2 и т. д.</summary>
    private static string MakeUniqueName(string baseName, string extension)
    {
        string fileName = baseName + extension;
        int counter = 1;

        while (File.Exists(Path.Combine(ImagesDirectory, fileName)))
        {
            fileName = baseName + "_" + counter + extension;
            counter++;
        }

        return fileName;
    }
}
