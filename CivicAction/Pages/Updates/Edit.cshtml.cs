using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using CivicAction.Data;
using CivicAction.Models;

namespace CivicAction.Pages.Updates
{
    public class EditModel : PageModel
    {
        private readonly CivicAction.Data.CivicActionContext _context;
        private readonly UserManager<AppUser> _userManager;
        private readonly IWebHostEnvironment _hostEnvironment;

        public EditModel(CivicAction.Data.CivicActionContext context, UserManager<AppUser> userManager, IWebHostEnvironment hostEnvironment)
        {
            _context = context;
            _userManager = userManager;
            _hostEnvironment = hostEnvironment;
        }

        [BindProperty]
        public Update Update { get; set; } = default!;

        [BindProperty]
        public FileViewModel FileUpload { get; set; } = new();

        public class FileViewModel
        {
            public IFormFile? FormFile { get; set; }
        }

        public Inclusion Inclusion { get; set; }

        public AppUser CurrentUser { get; set; } = default!;

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            CurrentUser = await _userManager.GetUserAsync(User);

            if (id == null)
            {
                return NotFound();
            }

            var update =  await _context.Updates.FirstOrDefaultAsync(m => m.Id == id);
            if (update == null)
            {
                return NotFound();
            }
            Update = update;            

            return Page();
        }

        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more information, see https://aka.ms/RazorPagesCRUD.
        public async Task<IActionResult> OnPostAsync(bool approved) //need to link this boolean to the actual buttons
        {
            CurrentUser = await _userManager.GetUserAsync(User);

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var project =  await _context.Projects.FirstOrDefaultAsync(p => p.Id == Update.ProjectId);
            if (project == null)
            {
                return NotFound();
            }

            var file = FileUpload.FormFile;
            string? oldFilePath = null;
            string? newFilePath = null;

            if (file != null && file.Length > 0)
            {
                string extension = Path.GetExtension(file.FileName).ToLowerInvariant();

                string[] allowedExtensions = { ".jpg", ".jpeg", ".png", ".gif" };

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError(
                        "FileUpload.FormFile",
                        "Only JPG, JPEG, PNG, and GIF files are allowed.");

                    return Page();
                }

                if (file.Length > 2097152)
                {
                    ModelState.AddModelError(
                        "FileUpload.FormFile",
                        "Image must be smaller than 2 MB.");

                    return Page();
                }

                oldFilePath = Update.FilePath;

                string folder = Path.Combine(_hostEnvironment.WebRootPath, "uploadfiles");
                Directory.CreateDirectory(folder);

                string fileName = $"update-{Update.Id}-{Guid.NewGuid():N}{extension}";
                newFilePath = Path.Combine(folder, fileName);

                using (var stream = new FileStream(newFilePath, FileMode.Create))
                {
                    await file.CopyToAsync(stream);
                }

                Update.FilePath = "/uploadfiles/" + fileName;
            }

            if (approved)
            {
                // This conditional changes the Project's Status to 'Approved' if it doesn't have any more updates
                if (await NumRemainingUpdates(Update.ProjectId ?? -1) == 1)
                {
                    project.Status = Status.Approved;
                    Update.Status = Status.Approved;
                    _context.Attach(Update).State = EntityState.Modified;

                    try
                    {
                        await _context.SaveChangesAsync();
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        if (!ProjectExists(project.Id))
                        {
                            return NotFound();
                        }
                        else
                        {
                            throw;
                        }
                    }
                }

                // Add update hours to the project for this particular student
                var inclusion = _context.Inclusions.FirstOrDefault(i => i.StudentId == Update.StudentId && i.ProjectId == Update.ProjectId);
                if (inclusion == null)
                {
                    return Page();
                }

                inclusion.Hours += Update.Hours;
                _context.Attach(Update).State = EntityState.Modified;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!InclusionExists(Inclusion.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }


                _context.Attach(Update).State = EntityState.Modified;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!UpdateExists(Update.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }
            else // if rejected
            {
                project.Status = Status.Rejected;
                Update.Status = Status.Rejected;
                _context.Attach(Update).State = EntityState.Modified;

                try
                {
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ProjectExists(project.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
            }

            // Delete old image after the database saves
            if (newFilePath != null && !string.IsNullOrWhiteSpace(oldFilePath))
            {
                string oldFileName = Path.GetFileName(oldFilePath);

                string oldPhysicalPath = Path.Combine(
                    _hostEnvironment.WebRootPath,
                    "uploadfiles",
                    oldFileName);

                if (System.IO.File.Exists(oldPhysicalPath))
                {
                    System.IO.File.Delete(oldPhysicalPath);
                }
            }

            return RedirectToPage("./Index");
        }

        private bool UpdateExists(int id)
        {
            return _context.Updates.Any(e => e.Id == id);
        }

        private bool ProjectExists(int id)
        {
            return _context.Projects.Any(p => p.Id == id);
        } 

        private bool InclusionExists(int id)
        {
            return _context.Inclusions.Any(i => i.Id == id);
        }       

        private async Task<int> NumRemainingUpdates(int projectId)
        {
            return await _context.Updates
                .AsNoTracking()
                .CountAsync(u => u.ProjectId == projectId && u.Status == Status.Pending);
        }
    }
}
