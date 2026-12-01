using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ganss.Xss;
using Markdig;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Blogging.Localization;

namespace Volo.Blogging.Pages.Blogs
{
    public class BloggingPageHelper : ITransientDependency
    {
        private readonly HtmlSanitizer _htmlSanitizer;

        public IHtmlLocalizer<BloggingResource> L { get; set; }

        public const string DefaultTitle = "Blog";

        public const int MaxShortContentLength = 200;

        public BloggingPageHelper()
        {
            _htmlSanitizer = new HtmlSanitizer();
            _htmlSanitizer.AllowedAttributes.Add("class");
            _htmlSanitizer.AllowedAttributes.Add("data-bs-toggle");
            _htmlSanitizer.AllowedAttributes.Add("data-bs-target");
        }

        public string GetTitle(string title = null)
        {
            if (string.IsNullOrWhiteSpace(title))
            {
                return DefaultTitle;
            }

            return title;
        }

        public string GetShortContent(string content)
        {
            // The rendered HTML is already sanitized; tags are only stripped here to build the plain text excerpt.
            var html = RenderMarkdownToHtmlAsString(content);
            var plainText = Regex.Replace(html, "<[^>]*>", "");

            if (string.IsNullOrWhiteSpace(plainText))
            {
                return "";
            }

            var shortContent = new StringBuilder();
            var lines = plainText.Split(Environment.NewLine).Where(s => !string.IsNullOrWhiteSpace(s));

            foreach (var line in lines)
            {
                if (shortContent.Length < MaxShortContentLength)
                {
                    shortContent.Append($" {line}");
                }

                if(shortContent.Length >= MaxShortContentLength)
                {
                    return shortContent.ToString().Substring(0, MaxShortContentLength) + "...";
                }
            }

            return shortContent.ToString();
        }

        public IHtmlContent RenderMarkdownToHtml(string content)
        {
            if(content.IsNullOrWhiteSpace())
            {
                return new HtmlString("");
            }

            var html = RenderMarkdownToHtmlAsString(content);

            html = ReplaceCodeBlocksLanguage(
                html,
                "language-C#",
                "language-csharp"
            );

            return new HtmlString(html);
        }

        protected string ReplaceCodeBlocksLanguage(string content, string currentLanguage, string newLanguage)
        {
            return Regex.Replace(content, "<code class=\"" + currentLanguage + "\">", "<code class=\"" + newLanguage + "\">", RegexOptions.IgnoreCase);
        }

        public string RenderMarkdownToHtmlAsString(string content)
        {
            if (content.IsNullOrWhiteSpace())
            {
                return "";
            }

            var html = Markdig.Markdown.ToHtml(Encoding.UTF8.GetString(Encoding.Default.GetBytes(content)),
                new MarkdownPipelineBuilder()
                    .UseAutoLinks()
                    .UseBootstrap()
                    .UseGridTables()
                    .UsePipeTables()
                    .Build());

            return _htmlSanitizer.Sanitize(html);
        }

        public LocalizedHtmlString GetLocalizedTimeAgoText(DateTime dt)
        {
            var timeDiff = DateTime.Now - dt;

            var diffInDays = (int) timeDiff.TotalDays;

            switch (diffInDays)
            {
                case >= 365:
                    return GetLocalizedTextAsSingularOrPlural("YearsAgo", "YearAgo", diffInDays / 365);
                case >= 30:
                    return GetLocalizedTextAsSingularOrPlural("MonthsAgo", "MonthAgo", diffInDays / 30);
                case >= 7:
                    return GetLocalizedTextAsSingularOrPlural("WeeksAgo", "WeekAgo", diffInDays / 7);
                case >= 1:
                    return GetLocalizedTextAsSingularOrPlural("DaysAgo", "DayAgo", diffInDays);
            }

            var diffInSeconds = (int) timeDiff.TotalSeconds;

            switch (diffInSeconds)
            {
                case >= 3600:
                    return GetLocalizedTextAsSingularOrPlural("HoursAgo", "HourAgo", diffInSeconds / 3600);
                case >= 60:
                    return GetLocalizedTextAsSingularOrPlural("MinutesAgo", "MinuteAgo", diffInSeconds / 60);
                case >= 1:
                    return  GetLocalizedTextAsSingularOrPlural("SecondsAgo", "SecondAgo", diffInSeconds);
                default:
                    return L["Now"];
            }
        }
        
        protected virtual LocalizedHtmlString GetLocalizedTextAsSingularOrPlural(string pluralKey, string singularKey, int value)
        {
            return value != 1 ? L[pluralKey, value] : L[singularKey, value];
        }
    }
}
