using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace AuditTrailReview.UISeleniumTest.Pages
{
    internal sealed class DashboardPage(IWebDriver driver)
    {
        private readonly WebDriverWait _wait = new(driver, TimeSpan.FromSeconds(15));

        public IWebElement Breadcrumb =>
            _wait.Until(d => d.FindElement(By.CssSelector("ol.breadcrumb li.breadcrumb-item.active")));

        public IWebElement TotalScansCard =>
            driver.FindElement(By.CssSelector(".card.bg-primary .stat-value"));

        public IWebElement ScansToReviewCard =>
            driver.FindElement(By.CssSelector(".card.bg-info .stat-value"));

        public IWebElement SystemsCard =>
            driver.FindElement(By.CssSelector(".card.bg-success .stat-value"));

        public IWebElement OverdueReviewsCard =>
            driver.FindElement(By.CssSelector(".card.bg-warning .stat-value"));

        public void WaitForLoad() => _ = Breadcrumb;
    }
}
