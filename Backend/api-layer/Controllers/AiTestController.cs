using System;
using System.IO;
using System.Threading.Tasks;
using Business_Layer.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/ai-test")]
public class AiTestController : ControllerBase
{
    private readonly IAiService _aiService;

    public AiTestController(IAiService aiService)
    {
        _aiService = aiService;
    }
}