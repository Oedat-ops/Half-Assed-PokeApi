using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Text.Json.Nodes;
using System.Collections.Generic;
using System.Linq;

//todo: Check everything works as intended
//todo: Add null and exception checks

namespace PokeApi.Api
{
    using PokeApi.Types;
    public static class PokeApiHandler
    {
        private static HttpClient _client = new HttpClient() { BaseAddress = new Uri("https://pokeapi.co/api/v2/") };


        public static async Task<int> GetPokemonPokedexIndexAsync(string name) => (await _client.GetFromJsonAsync<JsonNode>($"pokemon/{name}"))["id"].GetValue<int>();

        public static async Task<int> GetPokemonGenerationAsync(string name)
        {
            string generationUrl = (await _client.GetFromJsonAsync<JsonNode>($"pokemon-species/{name}"))["generation"]["url"].GetValue<string>();
            int lastIndex = generationUrl.Length - 1;

            int startOfLastSegment = StringLastIndexOf(generationUrl, '/', lastIndex);
            int endOfLastSegment = lastIndex;

            return Convert.ToInt32(StringRange(generationUrl, startOfLastSegment, endOfLastSegment));

            //Returns the index of the last ocurrence of a specified character from a specified index
            //Ignores the first element from the specified index
            int StringLastIndexOf(string str, char value, int startIndex) => str.LastIndexOf(value, startIndex - 1);

            //Returns the range of characters between two specified indexes within a string 
            //Ignores the first element from both indexes.
            string StringRange(string str, int startIndex, int lastIndex) => str[(startIndex + 1)..lastIndex];
        }

        public static async Task<PokemonCategory> GetPokemonCategoryAsync(string name)
        {
            return (await _client.GetFromJsonAsync<JsonNode>($"pokemon-species/{name}")) switch
            {
                var root when root["is_legendary"].GetValue<bool>() => PokemonCategory.Legendary,
                var root when root["is_mythical"].GetValue<bool>() => PokemonCategory.Mythical,
                _ => PokemonCategory.Common
            };
        }

        public static async Task<PokemonStats> GetPokemonStatsAsync(string name)
        {
            JsonNode statsNode = (await _client.GetFromJsonAsync<JsonNode>($"pokemon/{name}"))["stats"].AsArray();

            return new PokemonStats(
                Hp: statsNode[0][0].GetValue<int>(),
                Attack: statsNode[1][0].GetValue<int>(),
                Defense: statsNode[2][0].GetValue<int>(),
                SpecialAttack: statsNode[3][0].GetValue<int>(),
                SpecialDefense: statsNode[4][0].GetValue<int>(),
                Speed: statsNode[5][0].GetValue<int>()
            );
        }

        public static async Task<PokemonGenderPercent> GetPokemonGenderPercentAsync(string name)
        {
            JsonNode genderNode = (await _client.GetFromJsonAsync<JsonNode>($"pokemon-species/{name}"))["gender_rate"];

            return new PokemonGenderPercent(Convert.ToInt32(100 - (genderNode.GetValue<float>() / 8) * 100), 
                                            Convert.ToInt32(      (genderNode.GetValue<float>() / 8) * 100));
        }

        public static async Task<int> GetPokemonCatchPercentAsync(string pokemonName)
        {
            float probability = (await _client.GetFromJsonAsync<JsonNode>($"pokemon-species/{pokemonName}"))["capture_rate"].GetValue<float>();
            return Convert.ToInt32((probability/255) * 100);
        }

        public static async Task<PokemonType[]> GetPokemonTypesAsync(string name)
        {
            JsonArray typesNode = (await _client.GetFromJsonAsync<JsonNode>($"pokemon/{name}"))["types"].AsArray();
            List<PokemonType> types = new List<PokemonType>();

            foreach(JsonNode typeNode in typesNode)
            {
                JsonNode typeRoot = (await _client.GetFromJsonAsync<JsonNode>(typeNode["type"]["url"].GetValue<string>()))["damage_relations"];

                types.Add(new PokemonType(
                                            Type: typeNode["type"]["name"].GetValue<string>(),

                                            Immune: new(From: typeRoot["no_damage_from"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray(), 
                                                        To: typeRoot["no_damage_to"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray()),

                                            Effective: new(From: typeRoot["double_damage_from"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray(), 
                                                           To: typeRoot["double_damage_to"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray()),

                                            Ineffective: new(From: typeRoot["half_damage_from"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray(), 
                                                             To: typeRoot["half_damage_to"].AsArray().Select(type => type["name"].GetValue<string>()).ToArray())
                                         )                
                         );
            }

            return types.ToArray();
        }

        public static async Task<IPokemonData> GetPokemonDataAsync(string pokemonName) 
        {
            return PokemonDataBuilder
            .StartBuild()
            .SetPokedexIndex(await GetPokemonPokedexIndexAsync(pokemonName))
            .SetGeneration(await GetPokemonGenerationAsync(pokemonName))
            .SetName(pokemonName)
            .SetTypes(await GetPokemonTypesAsync(pokemonName))
            .SetStats(await GetPokemonStatsAsync(pokemonName))
            .SetCategory(await GetPokemonCategoryAsync(pokemonName))
            .SetCatchPercentage(await GetPokemonCatchPercentAsync(pokemonName))
            .SetGenderPercentage(await GetPokemonGenderPercentAsync(pokemonName))
            .EndBuild(); 
        }
    }
}


namespace PokeApi.Types
{
    public interface IPokedexIndex { IGeneration SetPokedexIndex(int index); }
    public interface IGeneration { IName SetGeneration(int generation); }
    public interface IName { ITypes SetName(string name); }
    public interface ITypes { IStats SetTypes(params PokemonType[] types); }
    public interface IStats { ICategory SetStats(PokemonStats stats); }
    public interface ICategory { ICatchPercentage SetCategory(PokemonCategory category); }
    public interface ICatchPercentage { IGenderPercentage SetCatchPercentage(int percentage); }
    public interface IGenderPercentage { IEndBuildPokemonData SetGenderPercentage(PokemonGenderPercent genderPercent); }
    public interface IEndBuildPokemonData { IPokemonData EndBuild(); }

    public class PokemonDataBuilder : IPokemonData, IPokedexIndex, IGeneration, IName, ITypes, IStats, ICategory, ICatchPercentage, IGenderPercentage, IEndBuildPokemonData
    {
        public int PokedexIndex { get; private set; }
        public int Generation { get; private set; }
        public string Name { get; private set; } = null!;
        public PokemonType[] Types { get; private set; } = null!;
        public PokemonStats Stats { get; private set; } = null!;
        public PokemonCategory Category { get; private set; }
        public int CatchPercentage { get; private set; }
        public PokemonGenderPercent GenderPercentage { get; private set; } = null!;

        private PokemonDataBuilder() {}

        public static IPokedexIndex StartBuild() => new PokemonDataBuilder();
        IGeneration IPokedexIndex.SetPokedexIndex(int index) 
        { PokedexIndex = index; return this; }

        IName IGeneration.SetGeneration(int generation) 
        { Generation = generation; return this; }

        ITypes IName.SetName(string name) 
        { Name = name; return this; }

        IStats ITypes.SetTypes(params PokemonType[] types) 
        { Types = types; return this; }

        ICategory IStats.SetStats(PokemonStats stats) 
        { Stats = stats; return this; }

        ICatchPercentage ICategory.SetCategory(PokemonCategory category) 
        { Category = category; return this; }

        IGenderPercentage ICatchPercentage.SetCatchPercentage(int percentage) 
        { CatchPercentage = percentage; return this; }

        IEndBuildPokemonData IGenderPercentage.SetGenderPercentage(PokemonGenderPercent percent) 
        { GenderPercentage = percent; return this; }

        IPokemonData IEndBuildPokemonData.EndBuild()
        { return this; }
    }

    public interface IPokemonData
    {
        public int PokedexIndex { get; }
        public int Generation { get; }
        public string Name { get; }
        public PokemonType[] Types { get; }
        public PokemonStats Stats { get; }
        public PokemonCategory Category { get; }
        public int CatchPercentage { get; }
        public PokemonGenderPercent GenderPercentage { get; }
    }

    public enum PokemonCategory { None, Common, Mythical, Legendary }
    public record TypeDuality(string[] From, string[] To);
    public record PokemonType(string Type, TypeDuality Immune, TypeDuality Effective, TypeDuality Ineffective);
    public record PokemonStats(int Hp, int Attack, int Defense, int SpecialAttack, int SpecialDefense, int Speed);
    public record PokemonGenderPercent(int MaleChance, int FemaleChance);

    /*
    public record PokemonTransformation
    {
        public PokemonTransformation[]? AdyacentNextEvolutions, AdyacentNextForms;
        public string Name;
        public (string Type, string Value) Requirement;

        public PokemonTransformation(string pokemonName, (string Type, string Value) requirement, PokemonTransformation[]? adyacentNextEvolutions, PokemonTransformation[]? adyacentNextForms)
        {
            Name = pokemonName;
            Requirement = requirement;
            AdyacentNextEvolutions = adyacentNextEvolutions;
            AdyacentNextForms = adyacentNextForms;
        }
    }
    */
}

