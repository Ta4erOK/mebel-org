using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using MebelOrg.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;

namespace MebelOrg;

/// <summary>
/// Форма добавления и редактирования товара (модуль 3).
/// Одно окно используется и для создания новой записи, и для правки существующей.
/// </summary>
public partial class ProductEditWindow : Window
{
    private readonly MebelOrgContext _context = new MebelOrgContext();
    private readonly bool _isNew;
    private Product _product;

    private FileInfo _selectedImage;
    private string _imageName = ImageStorage.Placeholder;
    private bool _imageRemoved;

    public ProductEditWindow(int? productId = null)
    {
        InitializeComponent();

        _isNew = productId == null;

        LoadDictionaries();

        if (_isNew)
        {
            Title = "Добавление товара — ООО «МебельОрг»";
            HeaderText.Text = "Добавление товара";
            IdLabel.Visibility = Visibility.Collapsed;
            IdBox.Visibility = Visibility.Collapsed;
            QuantityBox.Text = "0";
            DiscountBox.Text = "0";
            UpdateImagePreview();
            ArticleBox.Focus();
        }
        else
        {
            Title = "Редактирование товара — ООО «МебельОрг»";
            HeaderText.Text = "Редактирование товара";
            DeleteButton.Visibility = Visibility.Visible;

            _product = _context.Products.FirstOrDefault(product => product.Id == productId);
            if (_product == null)
            {
                MessageBox.Show(
                    "Товар не найден. Возможно, запись уже удалена.",
                    "Ошибка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                DialogResult = false;
                return;
            }

            FillFields();
        }
    }

    /// <summary>Справочники для выпадающих списков.</summary>
    private void LoadDictionaries()
    {
        CategoryBox.ItemsSource = _context.Categories.OrderBy(item => item.Name).ToList();
        ManufacturerBox.ItemsSource = _context.Manufacturers.OrderBy(item => item.Name).ToList();
        SupplierBox.ItemsSource = _context.Suppliers.OrderBy(item => item.Name).ToList();
        UnitBox.ItemsSource = _context.Units.OrderBy(item => item.Name).ToList();
    }

    /// <summary>Заполняет поля формы значениями выбранного товара.</summary>
    private void FillFields()
    {
        IdBox.Text = _product.Id.ToString();
        ArticleBox.Text = _product.Article;
        NameBox.Text = _product.Name;
        DescriptionBox.Text = _product.Description;
        PriceBox.Text = _product.Price.ToString("N2", CultureInfo.GetCultureInfo("ru-RU"));
        QuantityBox.Text = _product.Quantity.ToString();
        DiscountBox.Text = _product.Discount.ToString("0.##", CultureInfo.GetCultureInfo("ru-RU"));

        CategoryBox.SelectedValue = _product.CategoryId;
        ManufacturerBox.SelectedValue = _product.ManufacturerId;
        SupplierBox.SelectedValue = _product.SupplierId;
        UnitBox.SelectedValue = _product.UnitId;

        _imageName = string.IsNullOrWhiteSpace(_product.ImagePath)
            ? ImageStorage.Placeholder
            : _product.ImagePath;

        UpdateImagePreview();
    }

    /// <summary>Показывает текущее изображение товара или заглушку.</summary>
    private void UpdateImagePreview()
    {
        PreviewImage.Source = ImageStorage.GetImageWithoutCaching(_imageName);
        CurrentImageText.Text = _imageName == ImageStorage.Placeholder
            ? "Текущий файл: заглушка picture.png"
            : "Текущий файл: " + _imageName;
    }

    /// <summary>Показывает выбранный файл, не записывая его в папку приложения.</summary>
    private void ChangePhotoVisualOnly(FileInfo file)
    {
        if (file == null)
        {
            PreviewImage.Source = ImageStorage.GetImageWithoutCaching(ImageStorage.Placeholder);
            CurrentImageText.Text = "Будет использована заглушка picture.png";
            return;
        }

        PreviewImage.Source = ImageStorage.GetImageFromFile(file.FullName);
        CurrentImageText.Text = "Выбран файл: " + file.Name + " (будет сохранён в папку Images)";
    }

    private void ChooseImageClick(object sender, RoutedEventArgs e)
    {
        OpenFileDialog dialog = new OpenFileDialog
        {
            Title = "Выбор изображения товара",
            Filter = "Изображения (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
            CheckFileExists = true,
            Multiselect = false,
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        _selectedImage = new FileInfo(dialog.FileName);
        _imageRemoved = false;
        ChangePhotoVisualOnly(_selectedImage);
    }

    private void RemoveImageClick(object sender, RoutedEventArgs e)
    {
        MessageBoxResult answer = MessageBox.Show(
            "Удалить изображение товара? Будет использована заглушка picture.png.",
            "Удаление изображения",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (answer != MessageBoxResult.Yes)
        {
            return;
        }

        _selectedImage = null;
        _imageRemoved = true;
        ChangePhotoVisualOnly(null);
    }

    /// <summary>Удаляет файл изображения, если на него не ссылается другой товар.</summary>
    private void DeleteImageIfUnused(string imageName, int exceptProductId)
    {
        if (string.IsNullOrWhiteSpace(imageName) || imageName == ImageStorage.Placeholder)
        {
            return;
        }

        bool usedByOther = _context.Products.Any(product =>
            product.ImagePath == imageName && product.Id != exceptProductId);
        if (usedByOther)
        {
            return;
        }

        if (!ImageStorage.DeleteImage(imageName, out string error))
        {
            MessageBox.Show(
                "Изменения сохранены, но файл изображения удалить не удалось: " + error,
                "Предупреждение",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        string article = ArticleBox.Text.Trim();
        string name = NameBox.Text.Trim();

        if (article.Length == 0)
        {
            Error("Введите артикул товара.");
            ArticleBox.Focus();
            return;
        }

        if (name.Length == 0)
        {
            Error("Введите наименование товара.");
            NameBox.Focus();
            return;
        }

        if (CategoryBox.SelectedItem == null)
        {
            Error("Выберите категорию товара.");
            return;
        }

        if (ManufacturerBox.SelectedItem == null)
        {
            Error("Выберите производителя товара.");
            return;
        }

        if (SupplierBox.SelectedItem == null)
        {
            Error("Выберите поставщика товара.");
            return;
        }

        if (UnitBox.SelectedItem == null)
        {
            Error("Выберите единицу измерения.");
            return;
        }

        if (!TryParseNonNegative(PriceBox.Text, out decimal price))
        {
            Error("Цена должна быть неотрицательным числом. Например: 14322,50");
            PriceBox.Focus();
            return;
        }

        if (!int.TryParse(QuantityBox.Text.Trim(), out int quantity) || quantity < 0)
        {
            Error("Количество на складе должно быть целым неотрицательным числом.");
            QuantityBox.Focus();
            return;
        }

        if (!TryParseNonNegative(DiscountBox.Text, out decimal discount) || discount >= 100m)
        {
            Error("Скидка должна быть числом от 0 до 99,99.");
            DiscountBox.Focus();
            return;
        }

        try
        {
            string previousImage = _imageName;

            // Новый файл копируется в папку Images, иначе запоминается имя файла
            if (_selectedImage != null)
            {
                string saved = ImageStorage.SaveImage(_selectedImage, out string error);
                if (saved == null)
                {
                    Error("Не удалось сохранить изображение: " + error);
                    return;
                }

                _imageName = saved;
            }
            else if (_imageRemoved)
            {
                _imageName = ImageStorage.Placeholder;
            }

            Product target = _product;
            if (_isNew)
            {
                target = new Product();
                _context.Products.Add(target);
            }

            target.Article = article;
            target.Name = name;
            target.Description = DescriptionBox.Text.Trim();
            target.CategoryId = ((Category)CategoryBox.SelectedItem).Id;
            target.ManufacturerId = ((Manufacturer)ManufacturerBox.SelectedItem).Id;
            target.SupplierId = ((Supplier)SupplierBox.SelectedItem).Id;
            target.UnitId = ((Unit)UnitBox.SelectedItem).Id;
            target.Price = Math.Round(price, 2);
            target.Quantity = quantity;
            target.Discount = Math.Round(discount, 2);
            target.ImagePath = _imageName;

            _context.SaveChanges();

            if (previousImage != _imageName)
            {
                DeleteImageIfUnused(previousImage, target.Id);
            }

            DialogResult = true;
        }
        catch (Exception exception)
        {
            Error("Не удалось сохранить товар: " + exception.Message);
        }
    }

    private void DeleteClick(object sender, RoutedEventArgs e)
    {
        if (_product == null)
        {
            return;
        }

        try
        {
            bool inOrder = _context.OrderItems.Any(item => item.ProductId == _product.Id);
            if (inOrder)
            {
                Error("Товар входит в заказ, удалить его нельзя.");
                return;
            }

            MessageBoxResult answer = MessageBox.Show(
                "Удалить товар «" + _product.Name + "»? Действие необратимо.",
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (answer != MessageBoxResult.Yes)
            {
                return;
            }

            string imageName = _product.ImagePath;
            int productId = _product.Id;

            _context.Products.Remove(_product);
            _context.SaveChanges();

            DeleteImageIfUnused(imageName, productId);

            DialogResult = true;
        }
        catch (Exception exception)
        {
            Error("Не удалось удалить товар: " + exception.Message);
        }
    }

    private void CancelClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }

    /// <summary>Разбор неотрицательного числа: понимает и запятую, и точку, и пробелы-разделители.</summary>
    private static bool TryParseNonNegative(string text, out decimal value)
    {
        value = 0m;
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        string cleaned = new string(text.Where(character => !char.IsWhiteSpace(character) && character != '₽').ToArray());

        if (cleaned.Contains(',') && cleaned.Contains('.'))
        {
            cleaned = cleaned.Replace(".", string.Empty);
        }

        cleaned = cleaned.Replace(',', '.');

        if (!decimal.TryParse(cleaned, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
        {
            return false;
        }

        return value >= 0m;
    }

    private void Error(string message)
    {
        MessageBox.Show(message, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
