using OpenQA.Selenium;
using OpenQA.Selenium.Support.UI;

namespace CommunityComplaints.UITests.Pages;

/// <summary>
/// Page Object pattern: each page of the app gets a class that knows its URL and its elements.
/// Tests talk in user terms ("log in", "submit a complaint") and never contain CSS selectors,
/// so when a page's HTML changes, only its page class needs updating.
/// </summary>
public abstract class PageBase(IWebDriver browser, Uri baseUrl)
{
    protected IWebDriver Browser { get; } = browser;

    protected Uri BaseUrl { get; } = baseUrl;

    protected void GoTo(string path) => Browser.Navigate().GoToUrl(new Uri(BaseUrl, path));

    /// <summary>
    /// Waits up to 10 seconds for a condition. Pages load asynchronously after a click, so tests wait
    /// for what they expect instead of sleeping. Elements of the page being replaced are ignored.
    /// </summary>
    protected T WaitUntil<T>(Func<IWebDriver, T> condition)
    {
        var wait = new WebDriverWait(Browser, TimeSpan.FromSeconds(10));
        wait.IgnoreExceptionTypes(typeof(NoSuchElementException), typeof(StaleElementReferenceException));
        return wait.Until(condition);
    }

    /// <summary>Finds an element, waiting for it to appear.</summary>
    protected IWebElement Find(By by) => WaitUntil(d => d.FindElement(by));

    /// <summary>
    /// Clicks a button that submits a form, then waits until the browser has loaded the next page
    /// (the old page's &lt;html&gt; element goes "stale"). Without this, the test could read the old page.
    /// </summary>
    protected void ClickAndWaitForNextPage(IWebElement button)
    {
        var oldPage = Browser.FindElement(By.TagName("html"));
        button.Click();
        WaitUntil(_ => IsStale(oldPage));
    }

    protected static bool IsStale(IWebElement element)
    {
        try
        {
            _ = element.Enabled;
            return false;
        }
        catch (StaleElementReferenceException)
        {
            return true;
        }
        catch (UnknownErrorException ex) when (ex.Message.Contains("does not belong to the document", StringComparison.Ordinal))
        {
            // Chrome sometimes reports a node from the previous page this way
            // instead of as a stale element while the next page is loading.
            return true;
        }
    }

    protected void Type(By field, string text)
    {
        var input = Find(field);
        input.Clear();
        input.SendKeys(text);
    }

    protected void Choose(By select, string visibleText) => new SelectElement(Find(select)).SelectByText(visibleText);

    /// <summary>The path of the page the browser is on now, for example "/Account/Login".</summary>
    public string CurrentPath => new Uri(Browser.Url).AbsolutePath;

    /// <summary>The green "✓ ..." message the layout shows after a successful action.</summary>
    public string SuccessMessage => Find(By.CssSelector(".cc-alert-success")).Text;

    /// <summary>
    /// All red error texts on the page (summary and per-field), joined into one string.
    /// Waits until at least one error is visible, because the page reloads after a submit.
    /// </summary>
    public string ErrorText => WaitUntil(_ => CurrentErrors is { Length: > 0 } text ? text : null)!;

    private string CurrentErrors =>
        string.Join(" | ", Browser.FindElements(By.CssSelector(".cc-alert-error, .field-error"))
            .Select(e => e.Text).Where(t => !string.IsNullOrWhiteSpace(t)));
}
