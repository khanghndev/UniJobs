namespace HuitWorks.WebAPI.Helpers
{
    public static class NumberToWordsHelper
    {
        public static string ConvertNumberToWords(decimal number)
        {
            if (number == 0) return "Không";

            long num = (long)number;
            if (num == 0) return "Không";

            string result = "";

            // Billions
            if (num >= 1000000000)
            {
                result += ConvertHundreds((int)(num / 1000000000)) + " tỷ ";
                num %= 1000000000;
            }

            // Millions
            if (num >= 1000000)
            {
                result += ConvertHundreds((int)(num / 1000000)) + " triệu ";
                num %= 1000000;
            }

            // Thousands
            if (num >= 1000)
            {
                result += ConvertHundreds((int)(num / 1000)) + " nghìn ";
                num %= 1000;
            }

            // Hundreds, tens, units
            if (num > 0)
            {
                result += ConvertHundreds((int)num);
            }

            return result.Trim() + " đồng";
        }

        private static string ConvertHundreds(int num)
        {
            if (num == 0) return "";
            if (num < 10) return ConvertUnits(num);
            if (num < 100) return ConvertTens(num);

            int hundreds = num / 100;
            int remainder = num % 100;

            string result = ConvertUnits(hundreds) + " trăm";
            if (remainder > 0)
            {
                if (remainder < 10)
                    result += " linh " + ConvertUnits(remainder);
                else
                    result += " " + ConvertTens(remainder);
            }

            return result;
        }

        private static string ConvertTens(int num)
        {
            if (num < 10) return ConvertUnits(num);
            if (num == 10) return "mười";
            if (num < 20) return "mười " + (num == 15 ? "lăm" : num == 14 ? "bốn" : ConvertUnits(num % 10));

            int ten = num / 10;
            int unit = num % 10;

            string result = ConvertTensUnits(ten);
            if (unit > 0)
            {
                if (unit == 5) result += " lăm";
                else if (unit == 1 && ten > 1) result += " mốt";
                else result += " " + ConvertUnits(unit);
            }

            return result;
        }

        private static string ConvertTensUnits(int num)
        {
            return num switch
            {
                1 => "mười",
                2 => "hai mươi",
                3 => "ba mươi",
                4 => "bốn mươi",
                5 => "năm mươi",
                6 => "sáu mươi",
                7 => "bảy mươi",
                8 => "tám mươi",
                9 => "chín mươi",
                _ => ""
            };
        }

        private static string ConvertUnits(int num)
        {
            return num switch
            {
                1 => "một",
                2 => "hai",
                3 => "ba",
                4 => "bốn",
                5 => "năm",
                6 => "sáu",
                7 => "bảy",
                8 => "tám",
                9 => "chín",
                _ => ""
            };
        }
    }
}

