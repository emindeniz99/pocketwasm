static class Event {
  static int price;
  public static void OnEvent() {
    // Few coins? Pay less.
    price = Garden.Coins() < 1000 ? 60 : 120;
    int offer = Windows.Open("offer", false);
    Windows.Fill(offer,
      ["title", "picture", "count",
       "text", "time", "buy"],
      ["Spring flowers", "tulip", "×3",
       "3 tulips for you", "Today",
       price.ToString()]);
  }
  public static void OnWindow(int id, string part) {
    if (part == "buy" && Garden.Pay(price))
      Garden.Give("tulip", 3);
  }
}
