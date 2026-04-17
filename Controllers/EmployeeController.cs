using EmployeeMennage.AdDbContext;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EmployeeMennage.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class EmployeeController : ControllerBase
    {
        private readonly AddBbContext _context;

        public EmployeeController(AddBbContext context)
        {
            _context = context;
        }

        // =========================================
        // GET ALL (Filter + Pagination)
        // =========================================
        [HttpGet]
        public async Task<IActionResult> GetAll(string? name = null, string? district = null, int page = 1, int pageSize = 10)
        {
            try
            {
                // 2. Base query
                var query = _context.employee.AsQueryable();

                // 3. Apply filters
                if (!string.IsNullOrEmpty(name))
                    query = query.Where(x => x.employeeName.Contains(name));

                if (!string.IsNullOrEmpty(district))
                    query = query.Where(x => x.emDistrict.Contains(district));

                // 5. Count total records after filters
                var totalRecords = await query.CountAsync();

                // 6. Join with designation and apply pagination
                var data = await (from e in query
                                  join d in _context.designation
                                      on e.designationId equals d.designationId into dj
                                  from d in dj.DefaultIfEmpty()
                                  select new
                                  {
                                      e.employeeId,
                                      e.employeeName,
                                      e.emMail,
                                      e.emContact,
                                      e.emDistrict,
                                      e.address,
                                      e.designationId,
                                      e.imagePath,
                                      designationName = d != null ? d.designationName : null,
                                      e.role
                                  })
                                  .Skip((Math.Max(page, 1) - 1) * Math.Max(pageSize, 1))
                                  .Take(Math.Max(pageSize, 1))
                                  .ToListAsync();

                // 9. Return paged result
                return Ok(new
                {
                    totalRecords,
                    page = Math.Max(page, 1),
                    pageSize = Math.Max(pageSize, 1),
                    data
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        // =========================================
        // GET BY ID
        // =========================================
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            try
            {
                var employee = await _context.employee.FindAsync(id);

                if (employee == null)
                    return NotFound("Employee not found");

                return Ok(employee);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        // =========================================
        // CREATE
        // =========================================
        [HttpPost]
        public async Task<IActionResult> Create(EmployeeTBL model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                if (await _context.employee.AnyAsync(x => x.emContact == model.emContact))
                    return BadRequest("Contact already exists");

                if (await _context.employee.AnyAsync(x => x.emMail == model.emMail))
                    return BadRequest("Email already exists");

                model.createDate = DateTime.UtcNow;

                await _context.employee.AddAsync(model);
                await _context.SaveChangesAsync();

                return Ok(model);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        [HttpPost("upload")]
        public async Task<IActionResult> UploadImage(IFormFile file)
        {
            try
            {
                // 🔴 1. File null check
                if (file == null || file.Length == 0)
                {
                    return BadRequest("No file uploaded");
                }

                // 🔴 2. Folder path (dynamic)
                var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "image");

                // 🔴 3. Folder create if not exists
                if (!Directory.Exists(folderPath))
                {
                    Directory.CreateDirectory(folderPath);
                }

                // 🔴 4. Unique file name
                var fileName = Guid.NewGuid().ToString() + Path.GetExtension(file.FileName);

                // 🔴 5. Full file path
                var filePath = Path.Combine(folderPath, fileName);

                // 🔴 6. Save file
                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                // 🔴 7. Return image path
                var imagePath = "/image/" + fileName;

                return Ok(new { imagePath });
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }


        // =========================================
        // UPDATE
        // =========================================
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, EmployeeTBL model)
        {
            if (id != model.employeeId)
                return BadRequest("ID mismatch");

            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var existing = await _context.employee.FindAsync(id);

                if (existing == null)
                    return NotFound("Employee not found");

                if (await _context.employee
                    .AnyAsync(x => x.emContact == model.emContact && x.employeeId != id))
                    return BadRequest("Contact already exists");

                if (await _context.employee
                    .AnyAsync(x => x.emMail == model.emMail && x.employeeId != id))
                    return BadRequest("Email already exists");

                existing.employeeName = model.employeeName;
                existing.emContact = model.emContact;
                existing.emMail = model.emMail;
                existing.emDistrict = model.emDistrict;
                existing.address = model.address;
                existing.designationId = model.designationId;
                existing.designationName = model.designationName;
                await _context.SaveChangesAsync();

                return Ok(existing);
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        // =========================================
        // DELETE
        // =========================================
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            try
            {
                var employee = await _context.employee.FindAsync(id);

                if (employee == null)
                    return NotFound("Employee not found");

                _context.employee.Remove(employee);
                await _context.SaveChangesAsync();

                return Ok("Deleted Successfully");
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        // =========================================
        // LOGIN
        // =========================================
        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDTO model)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                // Authenticate using email and contact (as provided in LoginDTO)
                var user = await _context.employee
                    .FirstOrDefaultAsync(x => x.emMail == model.emMail && x.emContact == model.emContact);

                if (user == null)
                    return Unauthorized("Invalid email or contact");

                return Ok(new
                {
                    message = "Login Successful",
                    userId = user.employeeId,
                    email = user.emMail,
                    name = user.employeeName,
                    designation=user.designationName,
                    
                    user.role
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }
    }
}