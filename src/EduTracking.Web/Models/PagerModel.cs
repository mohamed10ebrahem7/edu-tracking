using EduTracking.Application.Admin;

namespace EduTracking.Web.Models;

/// <summary>What the shared admin pager needs: where we are, the filters to keep, and the list's action.</summary>
public record PagerModel(PageInfo Page, ListFilter Filter, string Action, string Noun);
