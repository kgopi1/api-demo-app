using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Swashbuckle.AspNetCore.Annotations;
using TaskAPI.Models;

namespace TaskAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TaskListController : ControllerBase
    {
        private readonly TaskContext _context;

        public TaskListController(TaskContext context)
        {
            _context = context;
        }

        [HttpGet("{userId}")]
        public async Task<IEnumerable<TaskList>> GetAll(string userId)
        {
            return await _context.TaskLists.Where(p => p.UserId == userId && p.IsDeleted != true).ToListAsync();
        }

        [HttpPost]
        public async Task<ActionResult> Post([FromBody] CreateTaskListRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userExists = await _context.Users.AnyAsync(i => i.UserId == request.UserId);
            if (!userExists)
            {
                return BadRequest();
            }

            var itemExists = await _context.TaskLists.AnyAsync(i => i.Title == request.TaskListTitle && i.UserId == request.UserId);
            if (itemExists)
            {
                return BadRequest();
            }

            var item = new TaskList
            {
                TaskListId = Guid.NewGuid().ToString("N"),
                UserId = request.UserId,
                CreatedOnUtc = DateTime.UtcNow,
                UpdatedOnUtc = DateTime.UtcNow,
                Title = request.TaskListTitle
            };

            _context.TaskLists.Add(item);
            await _context.SaveChangesAsync();
            return StatusCode(201);
        }

        [HttpDelete]
        [SwaggerResponse(204)]
        public async Task<IActionResult> Delete([FromBody] DeleteTaskListRequest request)
        {
            var item = await _context.TaskLists.FirstOrDefaultAsync(x => x.TaskListId == request.TaskListId && x.UserId == request.UserId && x.IsDeleted != true);
            if (item == null)
            {
                return NotFound();
            }

            item.IsDeleted = true;
            item.UpdatedOnUtc = DateTime.UtcNow;
            _context.Entry(item).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}
