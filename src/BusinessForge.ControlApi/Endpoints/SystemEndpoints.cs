using BusinessForge.Domain.ArchitectureProfiles;
using BusinessForge.Application.Features.Projects;
using System;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using BusinessForge.ControlApi.Auth.Authorization;
using BusinessForge.ControlApi.Auth.Configuration;
using BusinessForge.ControlApi.Auth.Endpoints;
using BusinessForge.ControlApi.Auth.Models;
using BusinessForge.ControlApi.Auth.Services;
using BusinessForge.Infrastructure.Persistence.Projects;
using BusinessForge.Infrastructure.Persistence.Projects.Migrations;
using BusinessForge.ControlApi.Persistence;
using BusinessForge.ControlApi.Workers;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using OpenTelemetry.Trace;

namespace BusinessForge.ControlApi.Endpoints;

internal static class SystemEndpoints
{
    internal static void MapHealthEndpoints(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "BusinessForge.ControlApi" }));
    }
}
