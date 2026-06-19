const fs = require('fs');
const path = require('path');

const content = fs.readFileSync('A:/HomeSync/backend/Features/Auth/AuthCommands.cs', 'utf-8');
const lines = content.split('\n');

const baseImports = `using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using HomeSync.Api.Architecture.CQRS;
using HomeSync.Api.Models;
using HomeSync.Api.Repositories;
using HomeSync.Api.DTOs.Requests;
using HomeSync.Api.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HomeSync.Api.Features.Auth.Commands;
`;

// Extract records
const recordRegex = /(?:\/\/\/[\s\S]*?\n)?public record (\w+).*/g;
let match;
const records = [];
let currentIndex = 0;

while ((match = recordRegex.exec(content)) !== null) {
  const name = match[1];
  const fullMatch = match[0];
  records.push({ name, text: fullMatch });
}

// Extract handlers
const handlerRegex = /(?:\/\/\/[\s\S]*?\n)?public class (\w+)Handler[\s\S]*?\n\}/g;
const handlers = [];

while ((match = handlerRegex.exec(content)) !== null) {
  const name = match[1];
  const fullMatch = match[0];
  handlers.push({ name, text: fullMatch });
}

const outDir = 'A:/HomeSync/backend/Features/Auth/Commands';

for (const record of records) {
  const handler = handlers.find(h => h.name === record.name);
  if (handler) {
    const fileContent = `${baseImports}\n${record.text}\n\n${handler.text}\n`;
    fs.writeFileSync(path.join(outDir, `${record.name}.cs`), fileContent);
    console.log(`Created ${record.name}.cs`);
  } else {
    const fileContent = `${baseImports}\n${record.text}\n`;
    fs.writeFileSync(path.join(outDir, `${record.name}.cs`), fileContent);
    console.log(`Created ${record.name}.cs without handler`);
  }
}
