using System.Text.RegularExpressions;

namespace SolvoSky.Easm.Infrastructure.Modules.VulnIntel.Libraries;

/// <summary>
/// A JavaScript library the Library Scanner recognises.
/// </summary>
/// <param name="Code">Stable short name, part of the finding key ("jquery").</param>
/// <param name="Name">Shown name ("jQuery").</param>
/// <param name="Package">Its npm package: the name OSV.dev and the npm registry know it by.</param>
/// <param name="Vendor">Who makes it.</param>
/// <param name="FileNames">File names before the version ("jquery" in jquery-3.5.1.min.js), lower-case.</param>
/// <param name="Aliases">Folder names that come before the version on CDNs ("/ajax/libs/jquery/3.5.1/"), lower-case.</param>
/// <param name="Banner">The licence comment at the top of the file, with the version in the group "v".</param>
internal sealed record JsLibrary(
    string Code,
    string Name,
    string Package,
    string Vendor,
    IReadOnlyList<string> FileNames,
    IReadOnlyList<string> Aliases,
    Regex? Banner);

/// <summary>
/// The JavaScript libraries the Library Scanner looks for: those most often found on public web sites and with a
/// history of security advisories. Recognised by our own rules only (file address, CDN folder, licence comment).
/// </summary>
internal static class JsLibraries
{
    private const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    /// <summary>A version as libraries write it: 1.12.4, 3.0.0-rc.1, 2.2 (at most three numbers).</summary>
    public const string VersionPattern = @"\d{1,4}\.\d{1,4}(?:\.\d{1,4})?(?:-(?:alpha|beta|rc)(?:\.?\d{1,3})?)?";

    private static Regex B(string pattern) => new(pattern.Replace("{V}", $"(?<v>{VersionPattern})", StringComparison.Ordinal), Options, TimeSpan.FromMilliseconds(250));

    public static readonly IReadOnlyList<JsLibrary> All =
    [
        new("jquery", "jQuery", "jquery", "OpenJS Foundation", ["jquery"], ["jquery"], B(@"jQuery (?:JavaScript Library )?v{V}")),
        new("jquery-ui", "jQuery UI", "jquery-ui", "OpenJS Foundation", ["jquery-ui", "jqueryui"], ["jqueryui", "jquery-ui"], B(@"jQuery UI - v{V}")),
        new("jquery-migrate", "jQuery Migrate", "jquery-migrate", "OpenJS Foundation", ["jquery-migrate"], ["jquery-migrate"], B(@"jQuery Migrate (?:- )?v{V}")),
        new("jquery-validation", "jQuery Validation", "jquery-validation", "jQuery Validation team", ["jquery.validate", "jquery-validate"], ["jquery-validate", "jquery-validation"], B(@"jQuery Validation Plugin (?:- )?v{V}")),
        new("bootstrap", "Bootstrap", "bootstrap", "Bootstrap team", ["bootstrap"], ["bootstrap", "twitter-bootstrap"], B(@"Bootstrap v{V} \(https?://getbootstrap")),
        new("angularjs", "AngularJS", "angular", "Google", ["angular"], ["angular.js", "angularjs"], B(@"AngularJS v{V}")),
        new("angular", "Angular", "@angular/core", "Google", [], [], null),
        new("react", "React", "react", "Meta", ["react"], ["react"], B(@"@license React v{V}\s+react\.")),
        new("react-dom", "React DOM", "react-dom", "Meta", ["react-dom"], ["react-dom"], B(@"@license React v{V}\s+react-dom\.")),
        new("vue", "Vue.js", "vue", "Vue team", ["vue"], ["vue"], B(@"Vue\.js v{V}")),
        new("lodash", "Lodash", "lodash", "OpenJS Foundation", ["lodash"], ["lodash", "lodash.js"], B(@"@license\s+lodash\s+{V}")),
        new("underscore", "Underscore.js", "underscore", "Jeremy Ashkenas", ["underscore"], ["underscore", "underscore.js"], B(@"Underscore\.js {V}")),
        new("moment", "Moment.js", "moment", "Moment team", ["moment"], ["moment", "moment.js"], B(@"moment\.js\s*(?://!\s*)?version\s*:\s*{V}")),
        new("handlebars", "Handlebars", "handlebars", "Handlebars team", ["handlebars"], ["handlebars", "handlebars.js"], B(@"handlebars v{V}")),
        new("dompurify", "DOMPurify", "dompurify", "Cure53", ["purify", "dompurify"], ["dompurify"], B(@"@license DOMPurify {V}")),
        new("knockout", "Knockout", "knockout", "Knockout team", ["knockout"], ["knockout"], B(@"Knockout JavaScript library v{V}")),
        new("backbone", "Backbone.js", "backbone", "Jeremy Ashkenas", ["backbone"], ["backbone", "backbone.js"], B(@"Backbone\.js {V}")),
        new("select2", "Select2", "select2", "Select2 team", ["select2"], ["select2"], B(@"Select2 {V}")),
        new("datatables", "DataTables", "datatables.net", "SpryMedia", ["jquery.datatables", "datatables"], ["datatables", "datatables.net"], B(@"DataTables {V}")),
        new("tinymce", "TinyMCE", "tinymce", "Tiny Technologies", ["tinymce"], ["tinymce"], B(@"TinyMCE version {V}")),
        new("ckeditor4", "CKEditor 4", "ckeditor4", "CKSource", [], ["ckeditor"], null),
        new("chartjs", "Chart.js", "chart.js", "Chart.js team", ["chart"], ["chart.js"], B(@"Chart\.js v{V}")),
        new("axios", "Axios", "axios", "Axios team", ["axios"], ["axios"], B(@"axios v{V}")),
        new("swiper", "Swiper", "swiper", "Vladimir Kharlampidi", ["swiper", "swiper-bundle"], ["swiper"], B(@"Swiper {V}")),
        new("sweetalert2", "SweetAlert2", "sweetalert2", "SweetAlert2 team", ["sweetalert2"], ["sweetalert2"], B(@"sweetalert2 v{V}")),
    ];

    private static readonly Dictionary<string, JsLibrary> ByFileName = All
        .SelectMany(l => l.FileNames.Select(n => (Name: n, Library: l)))
        .ToDictionary(x => x.Name, x => x.Library, StringComparer.OrdinalIgnoreCase);

    private static readonly Dictionary<string, JsLibrary> ByAlias = All
        .SelectMany(l => l.Aliases.Append(l.Package).Select(a => (Alias: a, Library: l)))
        .DistinctBy(x => x.Alias, StringComparer.OrdinalIgnoreCase)
        .ToDictionary(x => x.Alias, x => x.Library, StringComparer.OrdinalIgnoreCase);

    public static JsLibrary? FromFileName(string name) => ByFileName.GetValueOrDefault(name);

    public static JsLibrary? FromAlias(string folder) => ByAlias.GetValueOrDefault(folder);

    public static JsLibrary? Find(string code) => All.FirstOrDefault(l => string.Equals(l.Code, code, StringComparison.Ordinal));
}