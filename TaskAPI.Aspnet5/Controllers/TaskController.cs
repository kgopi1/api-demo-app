using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskAPI.Models;

namespace TaskAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TaskController : ControllerBase
    {
        private readonly TaskContext _context;

        public TaskController(TaskContext context)
        {
            _context = context;
        }

        [HttpGet("{taskListId}")]
        public async Task<IEnumerable<Models.Task>> GetAll(string taskListId)
        {
            return await _context.Tasks.Where(p => p.TaskListId == taskListId && p.IsDeleted != true).ToListAsync();
        }

        [HttpPost]
        public async Task<ActionResult> Post([FromBody] CreateTaskRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var itemExists = await _context.Tasks.AnyAsync(i => i.Title == request.TaskTitle && i.TaskListId == request.TaskListId && i.IsDeleted != true);
            if (itemExists)
            {
                return BadRequest();
            }

            var item = new Models.Task
            {
                TaskListId = request.TaskListId,
                TaskId = Guid.NewGuid().ToString("N"),
                CreatedOnUtc = DateTime.UtcNow,
                UpdatedOnUtc = DateTime.UtcNow,
                Title = request.TaskTitle
            };

            _context.Tasks.Add(item);
            await _context.SaveChangesAsync();

            var tasks = await _context.Tasks
                .Where(i => i.TaskListId == request.TaskListId && i.IsDeleted != true)
                .Select(p => new { Title = p.Title })
                .ToListAsync();

            var getTaskList = await _context.TaskLists.SingleOrDefaultAsync(i => i.TaskListId == request.TaskListId);
            if (getTaskList == null)
            {
                return NotFound(new { Message = "Task list not found." });
            }

            var user = await _context.Users.SingleOrDefaultAsync(u => u.UserId == getTaskList.UserId);
            return new JsonResult(new { User = user?.EmailAddress, Tasks = tasks, TaskList = getTaskList.Title });
        }

        [HttpPut]
        public async Task<ActionResult> Put([FromBody] UpdateTaskRequest request)
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var itemExists = await _context.Tasks.SingleOrDefaultAsync(i => i.TaskId == request.TaskId && i.TaskListId == request.TaskListId && i.IsDeleted != true);
            if (itemExists == null)
            {
                return BadRequest(new { Message = "Record not found. Make sure it exists" });
            }

            foreach (var item in request.Data ?? Array.Empty<Models.KeyValuePair>())
            {
                switch (item.Key)
                {
                    case TaskPropertyEnum.IsCompleted:
                        itemExists.IsCompleted = bool.Parse(item.Value);
                        break;
                    case TaskPropertyEnum.CompletedOn:
                        itemExists.CompletedOnUtc = DateTime.Parse(item.Value);
                        break;
                    case TaskPropertyEnum.DueOn:
                        itemExists.DueOnUtc = DateTime.Parse(item.Value);
                        break;
                    case TaskPropertyEnum.IsActive:
                        itemExists.IsActive = bool.Parse(item.Value);
                        break;
                    case TaskPropertyEnum.Title:
                        itemExists.Title = item.Value;
                        break;
                    default:
                        break;
                }
            }

            _context.Entry(itemExists).State = EntityState.Modified;
            await _context.SaveChangesAsync();
            return StatusCode(201);
        }

        [HttpDelete]
        public async Task<IActionResult> Delete([FromBody] DeleteTaskRequest request)
        {
            var item = await _context.Tasks.FirstOrDefaultAsync(x => x.TaskId == request.TaskId && x.TaskListId == request.TaskListId && x.IsDeleted != true);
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
