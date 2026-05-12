using OpenQA.Selenium;
using OpenQA.Selenium.Firefox;
using OpenQA.Selenium.Support.UI;
using SeleniumExtras.WaitHelpers;
using FluentAssertions;
using NUnit.Framework;

namespace DatesAndStuff.Web.Tests;

[TestFixture]
public class WizzAirTests
{
    private IWebDriver? driver;
    private WebDriverWait? wait;

    [SetUp]
    public void Setup()
    {
        var options = new FirefoxOptions();
        options.SetPreference("dom.webdriver.enabled", false);
        options.SetPreference("useAutomationExtension", false);

        driver = new FirefoxDriver(options);
        wait = new WebDriverWait(driver, TimeSpan.FromSeconds(25));
        driver.Manage().Window.Maximize();
    }

    [TearDown]
    public void Teardown()
    {
        driver?.Quit();
        driver?.Dispose();
    }

    private void ForceRemoveBanner(int retries = 5)
    {
        if (driver is not IJavaScriptExecutor js) return;
        for (int i = 0; i < retries; i++)
        {
            try
            {
                js.ExecuteScript("document.querySelector('#usercentrics-cmp-ui')?.remove();");
                var res = js.ExecuteScript("return document.querySelector('#usercentrics-cmp-ui') !== null");
                if (!(res is bool b && b)) break;
            }
            catch { }
            Thread.Sleep(400);
        }
    }

    private void RobustClick(By by)
    {
        wait!.Until(d =>
        {
            try
            {
                var element = d.FindElement(by);
                if (element.Displayed && element.Enabled)
                {
                    element.Click();
                    return true;
                }
                return false;
            }
            catch (StaleElementReferenceException) { return false; }
            catch (ElementClickInterceptedException) { return false; }
            catch (NoSuchElementException) { return false; }
        });
    }

    private void RobustSendKeys(By by, string text)
    {
        wait!.Until(d =>
        {
            try
            {
                var element = d.FindElement(by);
                if (element.Displayed && element.Enabled)
                {
                    element.Clear();
                    element.SendKeys(text);
                    return true;
                }
                return false;
            }
            catch (StaleElementReferenceException) { return false; }
            catch (NoSuchElementException) { return false; }
        });
    }

    private void RobustClickElement(IWebElement element)
    {
        var js = (IJavaScriptExecutor)driver!;
        js.ExecuteScript("arguments[0].scrollIntoView({block: 'center'});", element);
        Thread.Sleep(200);

        try
        {
            element.Click();
        }
        catch (Exception ex) when (ex is ElementClickInterceptedException || ex is ElementNotInteractableException)
        {
            js.ExecuteScript("arguments[0].click();", element);
        }
    }

    [Test]
    public void WizzAir_CheckFlights_NextWeek_BucharestToBudapest()
    {
        if (driver == null || wait == null) Assert.Fail("Driver fail.");

        driver!.Navigate().GoToUrl("https://wizzair.com/en-gb");

        ForceRemoveBanner();
        RobustClick(By.CssSelector("input[data-test='oneway']"));

        ForceRemoveBanner();
        RobustClick(By.CssSelector("input[data-test='search-departure-station']"));
        ForceRemoveBanner();
        RobustSendKeys(By.CssSelector("input[data-test='search-departure-station']"), "Bucharest");
        ForceRemoveBanner();
        RobustClick(By.XPath("//mark[text()='Bucharest']"));

        ForceRemoveBanner();
        RobustClick(By.CssSelector("input[data-test='search-arrival-station']"));
        ForceRemoveBanner();
        RobustSendKeys(By.CssSelector("input[data-test='search-arrival-station']"), "Budapest");
        ForceRemoveBanner();
        RobustClick(By.XPath("//mark[text()='Budapest']"));

        ForceRemoveBanner();
        RobustClick(By.CssSelector("button[data-test='flight-search-submit']"));

        wait!.Until(d => d.WindowHandles.Count > 1);
        driver.SwitchTo().Window(driver.WindowHandles.Last());

        wait.Until(d => d.FindElements(By.CssSelector(".column")).Count > 0);

        DateTime today = DateTime.Now;
        int daysUntilMonday = ((int)DayOfWeek.Monday - (int)today.DayOfWeek + 7) % 7;
        if (daysUntilMonday == 0) daysUntilMonday = 7; 

        DateTime nextMonday = today.AddDays(daysUntilMonday);
        DateTime nextSunday = nextMonday.AddDays(6);

        var availableFlights = driver.FindElements(By.CssSelector(".column")).ToList();
        if (availableFlights.Count >= daysUntilMonday) 
        {
            availableFlights.RemoveRange(0, daysUntilMonday);
        }
        
        availableFlights = availableFlights.Take(7)
            .Where(f => f.GetAttribute("class") != null && !f.GetAttribute("class")!.Contains("is-no-flight"))
            .ToList();

        availableFlights.Count.Should().BeGreaterThanOrEqualTo(1, 
            $"At least 1 flight expected between {nextMonday:yyyy-MM-dd} and {nextSunday:yyyy-MM-dd}");

        foreach (var flight in availableFlights)
        {
            try
            {
                wait.Until(d => d.FindElements(By.CssSelector(".column")).Count > 0);
                var timeElem = flight.FindElement(By.TagName("time"));
                wait.Until(ExpectedConditions.ElementToBeClickable(timeElem));

                ForceRemoveBanner();
                RobustClickElement(timeElem);
                
                wait.Until(ExpectedConditions.ElementToBeClickable(By.CssSelector("button[data-test='select-fare']")));
                var priceElem = flight.FindElements(By.CssSelector(".current-price")).FirstOrDefault();
                Console.WriteLine($"Flight on {flight.FindElement(By.TagName("time")).Text} has price: {priceElem?.Text}");

                if (priceElem != null && !string.IsNullOrEmpty(priceElem.Text))
                {
                    string cleanPrice = new string(priceElem.Text.Where(char.IsDigit).ToArray());
                    if (double.TryParse(cleanPrice, out double val) && val < 200)
                    {
                        var ss = ((ITakesScreenshot)driver).GetScreenshot();
                        ss.SaveAsFile(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "wizzair_deal.png"));
                        break;
                    }
                }
            }
            catch { }
        }
    }
}