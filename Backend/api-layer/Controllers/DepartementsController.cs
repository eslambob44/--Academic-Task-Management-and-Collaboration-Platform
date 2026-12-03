using Business_Layer.Interfaces;
using DataAccess_Layer.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace api_layer.Controllers;

[ApiController]
[Route("api/departements")]
public class DepartementsController : ControllerBase
{
    private readonly IDepartment _department;

    public DepartementsController(IDepartment department)
    {
        _department = department;
    }

    [HttpGet("departments")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<DepartmentDto>>> GetDepartments()
    {
        return Ok(await _department.getAll());
    }
}
