// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if DEBUG
namespace Ante.for_ShellRenderer.when_rendering;

public class and_it_is_served_under_a_path : Specification
{
    const string Shell = "<!DOCTYPE html><html><head><meta name=\"base-path\" content=\"\" /><title>Ante</title><script type=\"module\" src=\"./assets/app.js\"></script></head><body><div id=\"root\"></div></body></html>";
    string _underAPath = null!;
    string _atTheRoot = null!;

    void Because()
    {
        _underAPath = ShellRenderer.Render(Shell, new AnteOptions(), "/lobby");
        _atTheRoot = ShellRenderer.Render(Shell, new AnteOptions());
    }

    [Fact] void should_resolve_the_assets_under_the_path() => _underAPath.ShouldContain("<head><base href=\"/lobby/\" />");
    [Fact] void should_tell_the_frontend_where_its_api_is() => _underAPath.ShouldContain("<meta name=\"base-path\" content=\"/lobby\" />");
    [Fact] void should_resolve_the_assets_at_the_root_without_a_path() => _atTheRoot.ShouldContain("<head><base href=\"/\" />");
    [Fact] void should_leave_the_api_at_the_root_without_a_path() => _atTheRoot.ShouldContain("<meta name=\"base-path\" content=\"\" />");
}
#endif
