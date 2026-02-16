using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;

namespace MTW_Watch_Inventory_Control
{
    public partial class MTW_Watch_Inventory : Form
    {
        // I store items in memory so FE can scroll Left/Right.
        private readonly List<StoredItem> items = new List<StoredItem>();

        // Tracks which saved item FE is showing.
        private int currentIndex = -1;

        public MTW_Watch_Inventory()
        {
            InitializeComponent();

            // Defaults so the app never starts blank.
            txtBE_Markup.Text = "40";       // my standard markup %
            txtBE_Shipping.Text = "0";      // shipping often starts at 0
            txtBE_LotSize.Text = "1";       // prevents divide-by-zero
            txtFE_ItemDiscount.Text = "0";  // discount starts at 0
            txtFE_SalePrice.Text = "";      // no sale price until discount calc
        }

        // Minimal item record.
        private class StoredItem
        {
            public string ItemName { get; set; }
            public string ItemCode { get; set; }          // MTW cipher code
            public decimal ItemCostPerItem { get; set; }  // (lot cost + shipping) / lot size
            public decimal MarkupPct { get; set; }
            public decimal ListPrice { get; set; }
        }

        // -------------------------
        // REQUIRED CUSTOM FUNCTIONS
        // (params + non-void return)
        // -------------------------

        // Lot math: (lot cost + shipping) / lot size = true cost per item.
        private decimal CalculateItemCost(decimal lotCost, decimal shipping, int lotSize)
        {
            return (lotCost + shipping) / lotSize;
        }

        // Pricing math: list price = cost * (1 + markup%).
        private decimal ApplyMarkup(decimal itemCost, decimal markupPct)
        {
            return itemCost * (1m + (markupPct / 100m));
        }

        // Builds the readable raw code before cipher: item#/lotSize-itemCost(0.00).
        private string BuildRawItemCode(int itemNumber, int lotSize, decimal itemCost)
        {
            return $"{itemNumber}/{lotSize}-{itemCost:0.00}";
        }

        // Discount math: sale price = list * (1 - discount%).
        private decimal ApplyDiscount(decimal listPrice, int discountPct)
        {
            return listPrice * (1m - (discountPct / 100m));
        }

        // -------------------------
        // MY CIPHER (also non-void)
        // -------------------------

        // Map digits/punct to my MTW cipher:
        // 1 2 3 4 5 6 7 8 9 0 . /  ->  m a d t i n k e r s x y
        private string ToMTWCipher(string raw)
        {
            if (raw == null) return "";

            return raw
                .Replace("1", "M")
                .Replace("2", "A")
                .Replace("3", "D")
                .Replace("4", "T")
                .Replace("5", "I")
                .Replace("6", "N")
                .Replace("7", "K")
                .Replace("8", "E")
                .Replace("9", "R")
                .Replace("0", "S")
                .Replace(".", "X")
                .Replace("/", "Y");
        }

        // -------------------------
        // BACK END: Calculate/Add
        // -------------------------
        private void btnBE_Calculate_Click(object sender, EventArgs e)
        {
            // Item Name is required before saving a record.
			string name = txtBE_ItemName.Text.Trim();
			if (string.IsNullOrWhiteSpace(name))
			{
				MessageBox.Show("Enter an Item Name first.", "Missing Item Name");
				return;
			}

            // Validate number inputs (prevents crashes).
            if (!decimal.TryParse(txtBE_LotCost.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal lotCost) ||
                !decimal.TryParse(txtBE_Shipping.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal shipping) ||
                !int.TryParse(txtBE_LotSize.Text, out int lotSize) ||
                !int.TryParse(txtBE_LotItemNumber.Text, out int itemNumber) ||
                !decimal.TryParse(txtBE_Markup.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out decimal markupPct))
            {
                MessageBox.Show("Lot Cost, Shipping, Item Number, Lot Size, and Markup must be valid numbers.", "Input Error");
                return;
            }

            // Prevent divide-by-zero.
            if (lotSize == 0)
            {
                MessageBox.Show("Lot Size cannot be 0.", "Input Error");
                return;
            }

            // Keep item number meaningful inside the lot.
            if (itemNumber < 1 || itemNumber > lotSize)
            {
                MessageBox.Show("Item Number must be between 1 and Lot Size.", "Input Error");
                return;
            }

            // Use my custom functions.
            decimal itemCost = CalculateItemCost(lotCost, shipping, lotSize);      // cost per item
            decimal listPrice = ApplyMarkup(itemCost, markupPct);                  // list price
            string rawCode = BuildRawItemCode(itemNumber, lotSize, itemCost);      // raw code
            string cipherCode = ToMTWCipher(rawCode);                              // cipher code

            // Show BE results.
            txtBE_ItemCost.Text = itemCost.ToString("0.00");
            txtBE_ListPrice.Text = listPrice.ToString("0.00");
            txtBE_ItemCode.Text = cipherCode;

            // Save record (always add).
            items.Add(new StoredItem
            {
                ItemName = name,
                ItemCode = cipherCode,
                ItemCostPerItem = itemCost,
                MarkupPct = markupPct,
                ListPrice = listPrice
            });

            // Show newest item on FE.
            currentIndex = items.Count - 1;
            LoadFrontEndFromCurrent();

            // Discount is temp (reset after adding).
            ResetFrontEndTemp();
        }

        // -------------------------
        // FRONT END: Browse (wrap)
        // -------------------------
        private void btnFE_Left_Click(object sender, EventArgs e)
        {
            if (items.Count == 0) return;

            currentIndex--;
            if (currentIndex < 0) currentIndex = items.Count - 1; // wrap

            LoadFrontEndFromCurrent();
            ResetFrontEndTemp();
        }

        private void btnFE_Right_Click(object sender, EventArgs e)
        {
            if (items.Count == 0) return;

            currentIndex++;
            if (currentIndex >= items.Count) currentIndex = 0; // wrap

            LoadFrontEndFromCurrent();
            ResetFrontEndTemp();
        }

        // -------------------------
        // FRONT END: Discount input
        // -------------------------
        private void btnFE_Up_Click(object sender, EventArgs e) => ChangeDiscount(+5);
        private void btnFE_Down_Click(object sender, EventArgs e) => ChangeDiscount(-5);
        private void btnFE_Fine_Click(object sender, EventArgs e) => ChangeDiscount(+1);

        private void ChangeDiscount(int delta)
        {
            int discount = 0;
            int.TryParse(txtFE_ItemDiscount.Text, out discount);

            discount += delta;

            // // Keep discount between 0 and 100.
            if (discount < 0) discount = 0;
            if (discount > 100) discount = 100;

            txtFE_ItemDiscount.Text = discount.ToString();
        }

        // -------------------------
        // FRONT END: Apply discount
        // -------------------------
        private void btnFE_CalculateDisc_Click(object sender, EventArgs e)
        {
            if (items.Count == 0 || currentIndex < 0) return;

            int discountPct = 0;
            int.TryParse(txtFE_ItemDiscount.Text, out discountPct);

            decimal listPrice = items[currentIndex].ListPrice;

            // Use my discount function (params + return value).
            decimal salePrice = ApplyDiscount(listPrice, discountPct);

            txtFE_SalePrice.Text = salePrice.ToString("0.00");
        }

        // -------------------------
        // Helpers (display only)
        // -------------------------
        private void LoadFrontEndFromCurrent()
        {
            if (items.Count == 0 || currentIndex < 0) return;

            StoredItem it = items[currentIndex];

            txtFE_ItemName.Text = it.ItemName;
            txtFE_ItemCode.Text = it.ItemCode;
            txtFE_ListPrice.Text = it.ListPrice.ToString("0.00");

            // Sale price stays blank until I calculate discount.
            txtFE_SalePrice.Text = "";
        }

        private void ResetFrontEndTemp()
        {
            txtFE_ItemDiscount.Text = "0";
            txtFE_SalePrice.Text = "";
        }

        // BE convenience: click Item Name to replace it fast.
        private void txtBE_ItemName_Click(object sender, EventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtBE_ItemName.Text))
                txtBE_ItemName.SelectAll();
        }
    }
}
